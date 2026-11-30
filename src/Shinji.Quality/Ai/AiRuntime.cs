// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
namespace Shinji.Quality.Ai;

/// <summary>What the AI workers' exit codes mean on Windows, in words people can act on.</summary>
public static class AiRuntime
{
    // NTSTATUS values a process exits with when Windows cannot load it.
    const int DllNotFound = unchecked((int)0xC0000135), EntryPointNotFound = unchecked((int)0xC0000139), BadImage = unchecked((int)0xC000007B);

    /// <summary>A clear failure when the worker could not even start (no Vulkan driver), else null.</summary>
    public static SqeException? LoadFailure(string worker, int exitCode) => exitCode switch
    {
        DllNotFound or EntryPointNotFound => new SqeException(SqeError.EncoderUnavailable,
            $"{worker} needs a graphics driver with Vulkan support (vulkan-1.dll is missing or too old). Install or update the " +
            "NVIDIA, AMD or Intel graphics driver, then retry. Nothing was changed."),
        BadImage => new SqeException(SqeError.ToolFailed, $"{worker} is damaged or not a 64-bit Windows program; reinstall Shinji. Nothing was changed."),
        _ => null,
    };
}
