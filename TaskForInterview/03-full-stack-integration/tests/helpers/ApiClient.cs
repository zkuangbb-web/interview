using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace EcommerceTests.Helpers
{
    public class ApiClient
    {
        private readonly HttpClient _httpClient;

        public ApiClient(string baseUrl, string apiKey = null)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                throw new ArgumentException("API base URL must be provided", nameof(baseUrl));
            }

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri(baseUrl.TrimEnd('/'))
            };

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                _httpClient.DefaultRequestHeaders.Add("Authorization", apiKey);
            }
        }

        public async Task<PromotionResponse> CreatePromotionAsync(object promotionData)
        {
            var payload = JsonSerializer.Serialize(promotionData);
            using var request = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync("/admin/promotions", request);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            return ParsePromotionResponse(JsonDocument.Parse(content).RootElement);
        }

        public async Task<PromotionResponse> GetPromotionAsync(string promotionId)
        {
            using var response = await _httpClient.GetAsync($"/admin/promotions/{promotionId}");
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return ParsePromotionResponse(JsonDocument.Parse(content).RootElement);
        }

        public async Task DeletePromotionAsync(string promotionId)
        {
            using var response = await _httpClient.DeleteAsync($"/admin/promotions/{promotionId}");
            response.EnsureSuccessStatusCode();
        }

        public async Task ResetDatabaseAsync()
        {
            using var response = await _httpClient.PostAsync("/admin/reset", null);
            response.EnsureSuccessStatusCode();
        }

        private static PromotionResponse ParsePromotionResponse(JsonElement json)
        {
            return new PromotionResponse
            {
                PromotionId = GetString(json, "promotionId", "promotion_id"),
                Code = GetString(json, "code"),
                DiscountType = GetString(json, "discountType", "discount_type"),
                DiscountValue = GetInt(json, "discountValue", "discount_value"),
                Category = GetString(json, "category"),
                Status = GetString(json, "status"),
                CreatedAt = GetDateTime(json, "createdAt", "created_at")
            };
        }

        private static string GetString(JsonElement json, params string[] names)
        {
            foreach (var name in names)
            {
                if (json.TryGetProperty(name, out var property) && property.ValueKind != JsonValueKind.Null)
                {
                    return property.GetString() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        private static int GetInt(JsonElement json, params string[] names)
        {
            foreach (var name in names)
            {
                if (json.TryGetProperty(name, out var property) && property.TryGetInt32(out var value))
                {
                    return value;
                }

                if (json.TryGetProperty(name, out property) && property.TryGetDecimal(out var decimalValue))
                {
                    return (int)decimalValue;
                }
            }

            return 0;
        }

        private static DateTime GetDateTime(JsonElement json, params string[] names)
        {
            foreach (var name in names)
            {
                if (json.TryGetProperty(name, out var property))
                {
                    if (property.ValueKind == JsonValueKind.String && DateTime.TryParse(property.GetString(), out var result))
                    {
                        return result;
                    }
                }
            }

            return default;
        }
    }

    public class PromotionResponse
    {
        public string PromotionId { get; set; }
        public string Code { get; set; }
        public string DiscountType { get; set; }
        public int DiscountValue { get; set; }
        public string Category { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
