using System;

namespace Wardline;

/// <summary>Test helper standing in for the record "with" expression the old save type had.</summary>
public static class SaveEdit
{
    /// <summary>A copy of the save with the given changes.</summary>
    public static WorldSave With(this WorldSave save, Action<WorldSave> change)
    {
        WorldSave copy = save.Copy();
        change(copy);
        return copy;
    }
}
