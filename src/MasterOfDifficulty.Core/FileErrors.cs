using System;
using System.IO;

namespace MasterOfDifficulty.Core;

// The failures a disk can cause at any time (locked, full, read-only, no permission). Everything else is a bug and is not caught.
internal static class FileErrors
{
    public static bool IsFileError(Exception e) => e is IOException or UnauthorizedAccessException;
}
