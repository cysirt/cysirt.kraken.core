using System.Collections;

namespace cysirt.kraken.core
{
    internal class CyDataContainer<T> : ICyDataContainer where T : class
    {
        public string? Name { get; set; }
        public T? Data { get; set; }

        public bool IsEmpty() => Data is null or ICollection { Count: 0 };

        public int? GetCount() => (Data as ICollection)?.Count;
    }
}
