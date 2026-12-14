using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (Silkbound 0.3.27) A room object's place in its scene, the same in every game: the scene's name, then each step down
/// from a root object, by name and by how many earlier siblings share that name. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class ScenePath {
    private const char StepSeparator = '\u001f';
    private const char NthSeparator = '\u001e';

    /// <summary>The path of the scene's object reached by these steps (root first).</summary>
    public static string Join(string scene, IEnumerable<(string Name, int Nth)> steps) =>
        string.Join(StepSeparator.ToString(), new[] { scene }.Concat(steps.Select(s => s.Name + NthSeparator + s.Nth)));

    /// <summary>A path's scene and steps, or null when it is not one.</summary>
    public static (string Scene, List<(string Name, int Nth)> Steps)? Split(string path) {
        var parts = path.Split(StepSeparator);
        if (parts.Length < 2) return null;
        var steps = new List<(string, int)>();
        foreach (var part in parts.Skip(1)) {
            var cut = part.LastIndexOf(NthSeparator);
            if (cut < 0 || !int.TryParse(part.Substring(cut + 1), out var nth)) return null;
            steps.Add((part.Substring(0, cut), nth));
        }

        return (parts[0], steps);
    }

    /// <summary>How many of the siblings before this one share its name.</summary>
    public static int NthOf<T>(IEnumerable<T> siblings, T node, Func<T, string> nameOf) where T : class {
        var name = nameOf(node);
        return siblings.TakeWhile(s => !ReferenceEquals(s, node)).Count(s => nameOf(s) == name);
    }

    /// <summary>The nth node of that name, or null.</summary>
    public static T? Pick<T>(IEnumerable<T> nodes, string name, int nth, Func<T, string> nameOf) where T : class =>
        nodes.Where(n => nameOf(n) == name).Skip(nth).FirstOrDefault();
}
