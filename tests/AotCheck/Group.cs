using YHG.FastBF.Abstractions;
using YHG.FastBF.Binary;

public struct Vector : IBfSerializable
{
    public float x;
    public void WriteBf(NrbfClass r) => r.Set("x", x);
    public void ReadBf(NrbfClass r) => x = r.Get<float>("x");
}

public class EditableFieldGroup : IBfSerializable, IBfDeserialized
{
    public Dictionary<string, bool> bools = new();
    public Dictionary<string, float> floats = new();
    public Dictionary<string, string> strings = new();
    public Dictionary<string, Vector> vectors = new();
    public Dictionary<string, EditableFieldGroup[]> objArrays = new();
    public Dictionary<string, int[]> intArrays = new();
    public bool ready;

    public void WriteBf(NrbfClass r)
    {
        r.SetDict("bools", bools);
        r.SetDict("floats", floats);
        r.SetDict("strings", strings);
        r.SetDict("vectors", vectors);
        r.SetDict("objArrays", objArrays);
        r.SetDict("intArrays", intArrays);
    }

    public void ReadBf(NrbfClass r)
    {
        bools = r.GetDict<string, bool>("bools");
        floats = r.GetDict<string, float>("floats");
        strings = r.GetDict<string, string>("strings");
        vectors = r.GetObjectDict<string, Vector>("vectors");
        objArrays = r.GetObjectArrayDict<string, EditableFieldGroup>("objArrays");
        intArrays = r.GetDict<string, int[]>("intArrays");
    }

    public void OnDeserialized() => ready = true;

    public static bool RoundTrip()
    {
        var g = new EditableFieldGroup
        {
            bools = { ["b"] = true }, floats = { ["f"] = 2.5f }, strings = { ["s"] = "hi" },
            vectors = { ["v"] = new Vector { x = 9 } }, intArrays = { ["i"] = new[] { 1, 2 } },
            objArrays = { ["o"] = new[] { new EditableFieldGroup { floats = { ["c"] = 1 } } } }
        };
        var ms = new MemoryStream();
        using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteBfRoot(g);
        ms.Position = 0;
        using var rd = new BfReader(ms);
        var m = rd.ReadRootClass<EditableFieldGroup>();
        var child = m.objArrays["o"][0];
        return m.ready && child.ready && child.floats["c"] == 1 && m.bools["b"] && m.floats["f"] == 2.5f
            && m.strings["s"] == "hi" && m.vectors["v"].x == 9 && m.intArrays["i"].SequenceEqual(new[] { 1, 2 });
    }
}
