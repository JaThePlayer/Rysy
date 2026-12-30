using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.Gui;

internal static unsafe partial class ImGuiMemoryTracker
{
    private const nuint HeaderSize = 16;

    private static long _bytesInUse;

    public static long HeapSizeBytes => Interlocked.Read(ref _bytesInUse);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Alloc(nuint size, void* userData)
    {
        nuint totalSize = size + HeaderSize;

        void* allocation = NativeMemory.Alloc(totalSize);

        if (allocation == null)
            return null;

        *(nuint*)allocation = size;

        Interlocked.Add(ref _bytesInUse, checked((long)size));

        return (byte*)allocation + HeaderSize;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Free(void* ptr, void* userData)
    {
        if (ptr == null)
            return;

        void* allocation = (byte*)ptr - HeaderSize;

        nuint size = *(nuint*)allocation;

        Interlocked.Add(ref _bytesInUse, -checked((long)size));

        NativeMemory.Free(allocation);
    }

    public static void Load()
    {
        SetAllocatorFunctions(&Alloc, &Free, null);
    }

    [LibraryImport("cimgui", EntryPoint = "igSetAllocatorFunctions")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial void SetAllocatorFunctions(
        delegate* unmanaged[Cdecl]<nuint, void*, void*> allocFunc,
        delegate* unmanaged[Cdecl]<void*, void*, void> freeFunc,
        void* userData);
}
