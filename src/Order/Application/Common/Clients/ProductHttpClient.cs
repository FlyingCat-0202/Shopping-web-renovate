using System.Net;
using System.Net.Http.Json;
using ShoppingWeb.Ordering.Application.Common.Interfaces;

namespace ShoppingWeb.Ordering.Application.Common.Clients;

public class ProductHttpClient(HttpClient httpClient) : IProductService
{
    public async Task<ExternalProductDto?> GetProductByIdAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/api/product/{productId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ExternalProductDto>(cancellationToken);
    }
}
