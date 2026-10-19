namespace ShoppingWeb.Products.Domain;

public class Product
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? ImgUrl { get; private set; }
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public int InStock { get; private set; }
    public bool IsActive { get; private set; }
    public Guid CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;

    private Product() { }

    public static bool ValidateProduct(string _name, decimal _price, int _instock)
    {
        if (string.IsNullOrEmpty(_name)
            || _price < 0
            || _instock < 0)
        {
            return false;
        }

        return true;
    }

    public static Product CreateProduct(string _name, string? _imgurl, string? _description, decimal _price, int _instock, Guid _categoryid)
    {
        if (!ValidateProduct(_name, _price, _instock))
        {
            throw new ArgumentException();
        }

        return new Product
        {
            Id = Guid.NewGuid(),
            Name = _name,
            ImgUrl = _imgurl,
            Description = _description,
            Price = _price,
            InStock = _instock,
            CategoryId = _categoryid,
            IsActive = true
        };
    }

    public void UpdateDetails(string name, string? imgUrl, string? description, decimal price, int inStock, Guid categoryId)
    {
        if (!ValidateProduct(name, price, inStock))
        {
            throw new ArgumentException("Invalid product details provided.");
        }

        Name = name;
        ImgUrl = imgUrl;
        Description = description;
        Price = price;
        InStock = inStock;
        CategoryId = categoryId;
    }

    public void DeleteProduct()
    {
        IsActive = false;
    }
}
