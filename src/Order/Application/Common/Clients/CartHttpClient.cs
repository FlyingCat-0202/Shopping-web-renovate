using System.Net;
using System.Net.Http.Json;
using ShoppingWeb.Ordering.Application.Common.Interfaces;

namespace ShoppingWeb.Ordering.Application.Common.Clients;

public class CartHttpClient(HttpClient httpClient) : ICartService
{
    public async Task<ExternalCartDto?> GetCartByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/api/cart/{userId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ExternalCartDto>(cancellationToken);
    }
}
