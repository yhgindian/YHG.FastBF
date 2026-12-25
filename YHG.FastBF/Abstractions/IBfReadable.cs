using YHG.FastBF.Binary;

namespace YHG.FastBF.Abstractions
{
    /// <summary>
    /// Contract for classes capable of self-hydrating from an untyped NrbfClass record graph.
    /// </summary>
    public interface IBfReadable
    {
        /// <summary>
        /// Reads values directly from the parsed NRBF record.
        /// </summary>
        void ReadBf(NrbfClass record);
    }

    /// <summary>
    /// Optional callback executed right after the record has been read into the object.
    /// </summary>
    public interface IBfDeserialized
    {
        void OnDeserialized();
    }
}
