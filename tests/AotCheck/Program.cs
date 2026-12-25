using YHG.FastBF.Abstractions;
using YHG.FastBF.Binary;

var wood = new Texture { name = "wood", width = 64 };
var model = new Model
{
    title = "car", scale = 1.5f, kind = Kind.Heavy, pos = new Vec { x = 1, y = 2 },
    ids = new[] { 1, 2 }, tags = new[] { "a", "b" }, numbers = new() { 4, 5 },
    main = wood, list = new() { wood, new Texture { name = "iron" } },
    textures = new() { [5] = wood }, inventory = new() { ["gem"] = 3 },
    points = new[] { new Vec { x = 7 } }, parts = new[] { wood }
};
model.self = model;

var ms = new MemoryStream();
using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
    w.WriteBfRoot(model);
ms.Position = 0;
using var r = new BfReader(ms);
var m = r.ReadRootClass<Model>();

int failed = 0;
void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) failed++; }
Check("primitives", m.title == "car" && m.scale == 1.5f);
Check("enum, struct", m.kind == Kind.Heavy && m.pos.x == 1 && m.pos.y == 2);
Check("arrays", m.ids.SequenceEqual(model.ids) && m.tags.SequenceEqual(model.tags));
Check("list", m.numbers.SequenceEqual(model.numbers) && m.list.Count == 2 && m.list[1].name == "iron");
Check("dictionaries", m.textures[5].width == 64 && m.inventory["gem"] == 3);
Check("struct and class arrays", m.points[0].x == 7 && m.parts[0].name == "wood");
Check("shared reference stays shared", ReferenceEquals(m.main, m.list[0]) && ReferenceEquals(m.main, m.textures[5]));
Check("self reference", ReferenceEquals(m.self, m));
Check("null stays null", m.empty == null);
Check("dictionaries of structs and object arrays", EditableFieldGroup.RoundTrip());
return failed;

public enum Kind { Light, Heavy }

public struct Vec : IBfSerializable
{
    public float x, y;
    public void WriteBf(NrbfClass r) { r.Set("x", x); r.Set("y", y); }
    public void ReadBf(NrbfClass r) { x = r.Get<float>("x"); y = r.Get<float>("y"); }
}

public class Texture : IBfSerializable
{
    public string name = "";
    public int width;
    public void WriteBf(NrbfClass r) { r.Set("name", name); r.Set("width", width); }
    public void ReadBf(NrbfClass r) { name = r.Get<string>("name") ?? ""; width = r.Get<int>("width"); }
}

public class Model : IBfSerializable
{
    public string title = "";
    public float scale;
    public Kind kind;
    public Vec pos;
    public int[] ids = [];
    public string[] tags = [];
    public List<int> numbers = new();
    public Texture? main, empty;
    public Model? self;
    public List<Texture> list = new();
    public Dictionary<int, Texture> textures = new();
    public Dictionary<string, int> inventory = new();
    public Vec[] points = [];
    public Texture[] parts = [];

    public void WriteBf(NrbfClass r)
    {
        r.Set("title", title);
        r.Set("scale", scale);
        r.Set("kind", kind);
        r.Set("pos", pos);
        r.Set("ids", ids);
        r.SetArray("tags", tags);
        r.SetList("numbers", numbers);
        r.Set("main", main);
        r.Set("empty", empty);
        r.Set("self", self);
        r.SetList("list", list);
        r.SetDict("textures", textures);
        r.SetDict("inventory", inventory);
        r.SetArray("points", points);
        r.SetArray("parts", parts);
    }

    public void ReadBf(NrbfClass r)
    {
        title = r.Get<string>("title") ?? "";
        scale = r.Get<float>("scale");
        kind = r.Get<Kind>("kind");
        pos = r.GetStruct<Vec>("pos");
        ids = r.GetArray<int>("ids");
        tags = r.GetArray<string>("tags");
        numbers = r.GetList<int>("numbers");
        main = r.GetObject<Texture>("main");
        empty = r.GetObject<Texture>("empty");
        self = r.GetObject<Model>("self");
        list = r.GetObjectList<Texture>("list");
        textures = r.GetObjectDict<int, Texture>("textures");
        inventory = r.GetDict<string, int>("inventory");
        points = r.GetStructArray<Vec>("points");
        parts = r.GetObjectArray<Texture>("parts");
    }
}
