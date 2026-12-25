namespace YHG.FastBF.Binary
{
    public partial class BfReader
    {
        private void ResolveReferences()
        {
            foreach (object o in _objects.Values)
            {
                if (o is NrbfClass c)
                {
                    for (int i = 0; i < c.Values.Length; i++)
                        c.Values[i] = FixRef(c.Values[i]);
                }
                else if (o is object?[] a)
                {
                    for (int i = 0; i < a.Length; i++)
                        a[i] = FixRef(a[i]);
                }
            }
        }

        private object? FixRef(object? v) =>
            v is NrbfRef r ? (_objects.TryGetValue(r.Id, out object? target) ? target : null) : v;
    }
}