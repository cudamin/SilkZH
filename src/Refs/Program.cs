using Mono.Cecil;

// Make compile-only references in the workspace, never replace any game file.
var src = Path.Combine(args[0], "Hollow Knight Silksong_Data", "Managed");
var dst = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "../../../refs")).FullName;
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(src);
foreach (var file in new[] { "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll", "PlayMaker.dll", "TeamCherry.TK2D.dll" }) {
    using var asm = AssemblyDefinition.ReadAssembly(Path.Combine(src, file), new ReaderParameters { AssemblyResolver = resolver });
    foreach (var type in asm.MainModule.GetTypes()) {
        if (type.Name == "<Module>") continue;
        if (type.IsNested) type.IsNestedPublic = true;
        else type.IsPublic = true;
        foreach (var m in type.Methods) m.IsPublic = true;
        var events = type.Events.Select(e => e.Name).ToHashSet();
        foreach (var f in type.Fields) if (!events.Contains(f.Name)) f.IsPublic = true;
    }
    asm.Write(Path.Combine(dst, file));
    Console.WriteLine($"Prepared {file}");
}
