
namespace CacheAsidePattern;

internal interface IProductRepository
{
    Product? GetById(string id);

    void Upsert(Product product);
}
