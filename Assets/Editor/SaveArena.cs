using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The Arena is worked on in Assets/Arena. A package keeps its samples in a folder that Unity does not import, so the
/// finished state has to be put there.
/// </summary>
public static class SaveArena
{
    const string Work = "Assets/Arena", InPackage = "Packages/com.lazydude.framework/Samples~/Arena";

    [MenuItem("LazyDude Project/Save Arena Into the Package")]
    public static void Save()
    {
        AssetDatabase.SaveAssets();
        FileUtil.ReplaceDirectory(Work, InPackage);
        Debug.Log($"The package now holds this state of the Arena. {Difference()}");
    }

    /// <summary>The files that differ between the Arena here and the one in the package; empty when both are the same.</summary>
    public static string Difference()
    {
        var names = Files(Work).Union(Files(InPackage));
        return string.Join(", ", names.Where(n => !File.Exists(Work + n) || !File.Exists(InPackage + n) || !File.ReadAllBytes(Work + n).SequenceEqual(File.ReadAllBytes(InPackage + n))));
    }

    static string[] Files(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => f.Substring(folder.Length).Replace('\\', '/')).ToArray();
}
