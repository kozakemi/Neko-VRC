using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ABI.System;
using ABI.System.Collections;

namespace WinRT.Neko_VRCGenericHelpers;

internal static class GlobalVtableLookup
{
	[ModuleInitializer]
	internal static void InitializeGlobalVtableLookup()
	{
		ComWrappersSupport.RegisterTypeComInterfaceEntriesLookup(LookupVtableEntries);
		ComWrappersSupport.RegisterTypeRuntimeClassNameLookup(LookupRuntimeClassName);
	}

	private static ComWrappers.ComInterfaceEntry[] LookupVtableEntries(System.Type type)
	{
		switch (type.ToString())
		{
		case "System.Collections.Specialized.ReadOnlyList":
		case "System.Collections.Specialized.SingleItemReadOnlyList":
			return new ComWrappers.ComInterfaceEntry[2]
			{
				new ComWrappers.ComInterfaceEntry
				{
					IID = IListMethods.IID,
					Vtable = IListMethods.AbiToProjectionVftablePtr
				},
				new ComWrappers.ComInterfaceEntry
				{
					IID = IEnumerableMethods.IID,
					Vtable = IEnumerableMethods.AbiToProjectionVftablePtr
				}
			};
		case "System.Threading.Tasks.Task":
		case "System.Threading.Tasks.Task`1[System.Text.Json.Nodes.JsonObject]":
			return new ComWrappers.ComInterfaceEntry[1]
			{
				new ComWrappers.ComInterfaceEntry
				{
					IID = IDisposableMethods.IID,
					Vtable = IDisposableMethods.AbiToProjectionVftablePtr
				}
			};
		default:
			return null;
		}
	}

	private static string LookupRuntimeClassName(System.Type type)
	{
		switch (type.ToString())
		{
		case "System.Collections.Specialized.ReadOnlyList":
		case "System.Collections.Specialized.SingleItemReadOnlyList":
			return "Microsoft.UI.Xaml.Interop.IBindableVector";
		case "System.Threading.Tasks.Task":
		case "System.Threading.Tasks.Task`1[System.Text.Json.Nodes.JsonObject]":
			return "Windows.Foundation.IClosable";
		default:
			return null;
		}
	}
}
