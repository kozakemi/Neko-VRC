using System;
using System.Runtime.InteropServices;

namespace NekoVRC.WinUI.SteamVR;

internal sealed class D3D11OverlayTexture : IDisposable
{
	internal struct TextureDescription
	{
		public uint Width;

		public uint Height;

		public uint MipLevels;

		public uint ArraySize;

		public uint Format;

		public uint SampleCount;

		public uint SampleQuality;

		public uint Usage;

		public uint BindFlags;

		public uint CpuAccessFlags;

		public uint MiscFlags;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct AdapterDescription
	{
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string Description;

		public uint Vendor;

		public uint Device;

		public uint SubSystem;

		public uint Revision;

		public nuint VideoMemory;

		public nuint SystemMemory;

		public nuint SharedMemory;

		public uint LuidLow;

		public int LuidHigh;
	}

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int EnumAdapters(nint self, uint index, out nint adapter);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int GetAdapterDesc(nint self, out AdapterDescription desc);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int CreateTexture(nint self, ref TextureDescription desc, nint initial, out nint texture);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void UpdateResource(nint self, nint resource, uint subresource, nint box, nint data, uint rowPitch, uint depthPitch);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void ContextCall(nint self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int DeviceStatus(nint self);

	private nint _factory;

	private nint _device;

	private nint _context;

	private nint _texture;

	private readonly int _ownerThread = Environment.CurrentManagedThreadId;

	private readonly uint _rowPitch;

	public nint Handle => _texture;

	public ulong AdapterLuid { get; private set; }

	public D3D11OverlayTexture(int width, int height, ulong adapterLuid = 0uL, int adapterIndex = -1, bool software = false)
	{
		if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
		{
			throw new ArgumentOutOfRangeException("width");
		}
		_rowPitch = checked((uint)width * 4);
		nint num = IntPtr.Zero;
		try
		{
			Guid iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
			Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref iid, out _factory));
			if (!software)
			{
				EnumAdapters enumAdapters = Method<EnumAdapters>(_factory, 7);
				uint num2 = 0u;
				while (true)
				{
					int num3 = enumAdapters(_factory, num2, out var adapter);
					if (num3 == -2005270526)
					{
						break;
					}
					Marshal.ThrowExceptionForHR(num3);
					bool flag = false;
					try
					{
						Marshal.ThrowExceptionForHR(Method<GetAdapterDesc>(adapter, 8)(adapter, out var desc));
						ulong num4 = ((ulong)(uint)desc.LuidHigh << 32) | desc.LuidLow;
						flag = ((adapterLuid != 0L) ? (num4 == adapterLuid) : (adapterIndex >= 0 && num2 == (uint)adapterIndex));
						if (flag)
						{
							num = adapter;
							AdapterLuid = num4;
							break;
						}
					}
					finally
					{
						if (!flag)
						{
							Marshal.Release(adapter);
						}
					}
					num2++;
				}
				if (num == IntPtr.Zero)
				{
					throw new InvalidOperationException("无法找到 SteamVR 使用的显示适配器。");
				}
			}
			Marshal.ThrowExceptionForHR(D3D11CreateDevice(num, software ? 5u : 0u, IntPtr.Zero, 32u, IntPtr.Zero, 0u, 7u, out _device, out var _, out _context));
			TextureDescription desc2 = new TextureDescription
			{
				Width = (uint)width,
				Height = (uint)height,
				MipLevels = 1u,
				ArraySize = 1u,
				Format = 28u,
				SampleCount = 1u,
				BindFlags = 40u,
				MiscFlags = 2u
			};
			Marshal.ThrowExceptionForHR(Method<CreateTexture>(_device, 5)(_device, ref desc2, IntPtr.Zero, out _texture));
		}
		catch
		{
			Dispose();
			throw;
		}
		finally
		{
			if (num != IntPtr.Zero)
			{
				Marshal.Release(num);
			}
		}
	}

	public void Upload(nint rgba)
	{
		CheckThread();
		if (_texture == IntPtr.Zero)
		{
			throw new ObjectDisposedException("D3D11OverlayTexture");
		}
		if (rgba == IntPtr.Zero)
		{
			throw new ArgumentNullException("rgba");
		}
		Method<UpdateResource>(_context, 48)(_context, _texture, 0u, IntPtr.Zero, rgba, _rowPitch, 0u);
		Flush();
	}

	public void Flush()
	{
		CheckThread();
		if (_context == IntPtr.Zero)
		{
			throw new ObjectDisposedException("D3D11OverlayTexture");
		}
		Method<ContextCall>(_context, 111)(_context);
		Marshal.ThrowExceptionForHR(Method<DeviceStatus>(_device, 39)(_device));
	}

	private void CheckThread()
	{
		if (Environment.CurrentManagedThreadId != _ownerThread)
		{
			throw new InvalidOperationException("D3D11 面板纹理必须在创建线程中使用。");
		}
	}

	internal static T Method<T>(nint instance, int slot) where T : Delegate
	{
		return Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));
	}

	public void Dispose()
	{
		CheckThread();
		Release(ref _texture);
		Release(ref _context);
		Release(ref _device);
		Release(ref _factory);
	}

	private static void Release(ref nint pointer)
	{
		if (pointer != IntPtr.Zero)
		{
			nint pUnk = pointer;
			pointer = IntPtr.Zero;
			Marshal.Release(pUnk);
		}
	}

	[DllImport("dxgi.dll", ExactSpelling = true)]
	private static extern int CreateDXGIFactory1(ref Guid iid, out nint factory);

	[DllImport("d3d11.dll", ExactSpelling = true)]
	private static extern int D3D11CreateDevice(nint adapter, uint driver, nint software, uint flags, nint featureLevels, uint featureCount, uint sdkVersion, out nint device, out uint featureLevel, out nint context);
}
