namespace ShoppingWeb.Products.Domain;

public class Category
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public List<Product> Products { get; private set; } = null!;

    private Category() { }

    public static Category Create(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Category
        {
            Id = Guid.NewGuid(),
            Name = name.Trim()
        };
    }
}
