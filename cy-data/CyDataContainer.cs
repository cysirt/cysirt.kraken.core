
namespace cysirt.kraken.core
{
    internal class CyDataContainer<T> : ICyDataContainer where T : class
    {
        public string? Name { get; set; }
        public T? Data { get; set; }
    }
}
