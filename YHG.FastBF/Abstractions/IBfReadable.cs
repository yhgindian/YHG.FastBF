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
    /// Read and write in one contract. No registry and no reflection: safe for Native AOT.
    /// </summary>
    public interface IBfSerializable : IBfReadable
    {
        /// <summary>Puts the values into the record with Set, SetList, SetDict or SetArray.</summary>
        void WriteBf(NrbfClass record);
    }

    /// <summary>
    /// Optional callback executed right after the record has been read into the object.
    /// </summary>
    public interface IBfDeserialized
    {
        void OnDeserialized();
    }
}
