// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji Quality Engine. Copyright (C) 2026 The Shinji developers.
namespace Shinji.Quality;

/// <summary>The kinds of failure the engine reports, so the window can say what failed and what the user can do.</summary>
public enum SqeError
{
    ToolMissing,
    ToolFailed,
    UnsupportedInput,
    CorruptInput,
    MissingInput,
    InvalidRequest,
    EncoderUnavailable,
    ValidationFailed,
    DiskFull,
    Canceled,
}

/// <summary>
/// A failure with its kind and a message written for people. The original footage is never written by the engine, so
/// every one of these leaves it as it was (<see cref="OriginalSafe"/>).
/// </summary>
public sealed class SqeException(SqeError kind, string message, Exception? inner = null) : Exception(message, inner)
{
    public SqeError Kind { get; } = kind;

    /// <summary>Always true: the engine only reads sources and writes to a temporary file beside the output.</summary>
    public bool OriginalSafe => true;
}
