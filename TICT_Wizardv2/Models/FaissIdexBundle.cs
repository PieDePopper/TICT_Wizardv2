using FaissMask;

namespace TICT_Wizardv2.Models
{
    public sealed class FaissIndexBundle : IDisposable
    {
        public IndexFlatL2 BaseIndex { get; }
        public IndexIDMap IdMap { get; }
        public FaissIndexBundle(IndexFlatL2 baseIndex, IndexIDMap idMap)
        {
            BaseIndex = baseIndex;
            IdMap = idMap;
        }
        public void Dispose()
        {
            // Belangrijk: eerst de "outer" index, daarna pas de base index.
            IdMap?.Dispose();
            BaseIndex?.Dispose();
        }
    }
}
