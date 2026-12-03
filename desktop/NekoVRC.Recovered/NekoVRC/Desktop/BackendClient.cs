using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace NekoVRC.Desktop;

public sealed class BackendClient : IAsyncDisposable
{
	private NamedPipeServerStream? _pipe;

	private StreamReader? _reader;

	private StreamWriter? _writer;

	private Process? _process;

	private EventWaitHandle? _stopSignal;

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1);

	private readonly object _lifecycle = new object();

	private Task? _disposeTask;

	private Task? _openTask;

	private bool _closing;

	private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

	private int _counter;

	public string Diagnostics { get; private set; } = "";

	public Task OpenAsync(string? configDir = null, bool isolatedTest = false)
	{
		lock (_lifecycle)
		{
			if (_closing)
			{
				throw new ObjectDisposedException("BackendClient");
			}
			if (_openTask != null)
			{
				throw new InvalidOperationException("后台连接已经打开。");
			}
			_openTask = OpenCoreAsync(configDir, isolatedTest);
			return FinishOpenAsync(_openTask);
		}
	}

	private async Task FinishOpenAsync(Task opening)
	{
		try
		{
			await opening;
		}
		catch
		{
			await DisposeAsync();
			throw;
		}
	}

	private async Task OpenCoreAsync(string? configDir, bool isolatedTest)
	{
		string text = "NekoVRC-" + Guid.NewGuid().ToString("N");
		_stopSignal = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Local\\" + text + "-Stop");
		_pipe = new NamedPipeServerStream(text, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
		string text2 = Path.Combine(AppContext.BaseDirectory, "backend", "Neko-VRC.Backend.exe");
		ProcessStartInfo processStartInfo = new ProcessStartInfo
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardError = true
		};
		if (File.Exists(text2))
		{
			processStartInfo.FileName = text2;
		}
		else
		{
			DirectoryInfo directoryInfo = new DirectoryInfo(AppContext.BaseDirectory);
			while (directoryInfo != null && !File.Exists(Path.Combine(directoryInfo.FullName, "neko_backend.py")))
			{
				directoryInfo = directoryInfo.Parent;
			}
			if (directoryInfo == null)
			{
				throw new FileNotFoundException("找不到控制后台，请使用完整发布包。");
			}
			processStartInfo.FileName = Path.Combine(directoryInfo.FullName, ".venv", "Scripts", "python.exe");
			processStartInfo.ArgumentList.Add(Path.Combine(directoryInfo.FullName, "neko_backend.py"));
			processStartInfo.WorkingDirectory = directoryInfo.FullName;
		}
		processStartInfo.ArgumentList.Add("--pipe");
		processStartInfo.ArgumentList.Add(text);
		processStartInfo.ArgumentList.Add("--stop-event");
		processStartInfo.ArgumentList.Add("Local\\" + text + "-Stop");
		processStartInfo.ArgumentList.Add("--frontend");
		processStartInfo.ArgumentList.Add(Environment.ProcessPath);
		if (configDir != null)
		{
			processStartInfo.ArgumentList.Add("--config-dir");
			processStartInfo.ArgumentList.Add(configDir);
		}
		if (isolatedTest)
		{
			processStartInfo.ArgumentList.Add("--isolated-test");
		}
		_process = Process.Start(processStartInfo) ?? throw new IOException("无法启动控制后台。");
		_process.ErrorDataReceived += (object _, DataReceivedEventArgs e) =>
		{
			if (e.Data != null)
			{
				string text3 = Diagnostics + e.Data + "\n";
				int num = Math.Min(Diagnostics.Length + e.Data.Length + 1, 6000);
				Diagnostics = text3.Substring(text3.Length - num);
			}
		};
		_process.BeginErrorReadLine();
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
		timeout.CancelAfter(TimeSpan.FromSeconds(25L));
		try
		{
			Task connected = _pipe.WaitForConnectionAsync(timeout.Token);
			Task exited = _process.WaitForExitAsync(timeout.Token);
			if (await Task.WhenAny(connected, exited) == exited && !_pipe.IsConnected)
			{
				throw new IOException($"控制后台提前退出（{_process.ExitCode}）。" + Diagnostics);
			}
			await connected;
		}
		catch (Exception ex)
		{
			throw new IOException("控制后台未连接。" + ex.Message + Diagnostics, ex);
		}
		finally
		{
			timeout.Cancel();
		}
		lock (_lifecycle)
		{
			if (_closing)
			{
				throw new ObjectDisposedException("BackendClient");
			}
			_reader = new StreamReader(_pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), detectEncodingFromByteOrderMarks: false, 4096, leaveOpen: true);
			_writer = new StreamWriter(_pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 4096, leaveOpen: true)
			{
				AutoFlush = true
			};
		}
	}

	public async Task<JsonObject> CallAsync(string method, JsonObject? data = null)
	{
		using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35L));
		await _gate.WaitAsync(timeout.Token);
		try
		{
			if (_writer == null || _reader == null)
			{
				throw new IOException("后台未连接。");
			}
			int id = ++_counter;
			string text = new JsonObject
			{
				["id"] = id,
				["method"] = method,
				["data"] = data?.DeepClone()
			}.ToJsonString();
			await _writer.WriteLineAsync(text.AsMemory(), timeout.Token);
			JsonObject jsonObject = JsonNode.Parse((await _reader.ReadLineAsync(timeout.Token)) ?? throw new IOException("后台连接已断开。" + Diagnostics)).AsObject();
			JsonNode? jsonNode = jsonObject["id"];
			if (jsonNode == null || jsonNode.GetValue<int>() != id)
			{
				throw new IOException("后台响应序号错误。");
			}
			JsonNode? jsonNode2 = jsonObject["ok"];
			if (jsonNode2 == null || !jsonNode2.GetValue<bool>())
			{
				throw new InvalidOperationException(jsonObject["error"]?.GetValue<string>() ?? "操作失败。");
			}
			return jsonObject;
		}
		catch (OperationCanceledException)
		{
			_pipe?.Dispose();
			throw new IOException("后台响应超时，已断开控制连接。");
		}
		finally
		{
			_gate.Release();
		}
	}

	public ValueTask DisposeAsync()
	{
		lock (_lifecycle)
		{
			if (_disposeTask == null)
			{
				_closing = true;
				_disposeTask = DisposeCoreAsync();
			}
			return new ValueTask(_disposeTask);
		}
	}

	private async Task DisposeCoreAsync()
	{
		await Task.Yield();
		_lifetime.Cancel();
		_stopSignal?.Set();
		try
		{
			if (_pipe?.IsConnected ?? false)
			{
				await CallAsync("shutdown").WaitAsync(TimeSpan.FromSeconds(6L));
			}
		}
		catch
		{
		}
		_pipe?.Dispose();
		if (_process != null)
		{
			try
			{
				await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8L));
			}
			catch
			{
				if (!_process.HasExited)
				{
					_process.Kill(entireProcessTree: true);
				}
			}
			_process.Dispose();
		}
		_stopSignal?.Dispose();
	}

	public void EmergencyStop()
	{
		lock (_lifecycle)
		{
			if (_disposeTask == null)
			{
				_stopSignal?.Set();
			}
		}
	}
}
