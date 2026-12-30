using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.Helpers;

internal static unsafe partial class SDLMemoryTracker
{
    public static bool Loaded { get; private set; }

    private const nuint HeaderSize = 16;

    private static long _bytesInUse;

    public static long HeapSizeBytes => Interlocked.Read(ref _bytesInUse);

    private static bool TryGetTotalSize(nuint size, out nuint total)
    {
        if (size > nuint.MaxValue - HeaderSize)
        {
            total = 0;
            return false;
        }

        total = size + HeaderSize;
        return true;
    }

    private static void* Allocate(nuint size, bool zeroed)
    {
        nuint totalSize = size + HeaderSize;

        void* allocation = zeroed
            ? NativeMemory.AllocZeroed(totalSize)
            : NativeMemory.Alloc(totalSize);

        if (allocation == null)
            return null;

        *(nuint*)allocation = size;

        Interlocked.Add(ref _bytesInUse, (long)size);

        return (byte*)allocation + HeaderSize;
    }

    private static void Release(void* ptr)
    {
        if (ptr == null)
            return;

        void* allocation = (byte*)ptr - HeaderSize;

        nuint size = *(nuint*)allocation;

        Interlocked.Add(ref _bytesInUse, -(long)size);

        NativeMemory.Free(allocation);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Malloc(nuint size)
    {
        return Allocate(size, zeroed: false);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Calloc(nuint nmemb, nuint size)
    {
        if (size != 0 && nmemb > nuint.MaxValue / size)
            return null;

        nuint totalSize = nmemb * size;

        return Allocate(totalSize, zeroed: true);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Realloc(void* ptr, nuint newSize)
    {
        if (ptr == null)
            return Allocate(newSize, zeroed: false);

        if (newSize == 0)
        {
            Release(ptr);
            return null;
        }

        if (!TryGetTotalSize(newSize, out nuint totalSize))
            return null;

        void* allocation = (byte*)ptr - HeaderSize;

        nuint oldSize = *(nuint*)allocation;

        void* newAllocation = NativeMemory.Realloc(allocation, totalSize);

        if (newAllocation == null)
            return null;

        *(nuint*)newAllocation = newSize;

        Interlocked.Add(ref _bytesInUse, (long)newSize - (long)oldSize);

        return (byte*)newAllocation + HeaderSize;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Free(void* ptr)
    {
        Release(ptr);
    }

    public static bool Load()
    {
        Loaded = true;
        return SetMemoryFunctions(&Malloc, &Calloc, &Realloc, &Free) == 0;
    }

    [LibraryImport("SDL3", EntryPoint = "SDL_SetMemoryFunctions")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int SetMemoryFunctions(
        delegate* unmanaged[Cdecl]<nuint, void*> mallocFunc,
        delegate* unmanaged[Cdecl]<nuint, nuint, void*> callocFunc,
        delegate* unmanaged[Cdecl]<void*, nuint, void*> reallocFunc,
        delegate* unmanaged[Cdecl]<void*, void> freeFunc);
}