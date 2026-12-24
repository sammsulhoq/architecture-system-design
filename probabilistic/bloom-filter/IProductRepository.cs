namespace BloomFilterDemo;

internal interface IProductRepository
{
    Product? GetById(string id);

    void Upsert(Product product);

    IReadOnlyList<string> GetAllIds();
}