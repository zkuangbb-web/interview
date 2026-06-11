using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using EcommerceTests.Helpers;
using EcommerceTests.PageObjects;

namespace EcommerceTests.Integration
{
    [TestFixture]
    public class PromotionFlowTests : PageTest
    {
        private ApiClient _apiClient;
        private DatabaseHelper _dbHelper;
        private string _testPromotionId;
        private TestConfiguration _config;

        [SetUp]
        public async Task Setup()
        {
            _config = LoadConfiguration();
            _apiClient = new ApiClient(_config.Api.BaseUrl);
            _dbHelper = new DatabaseHelper(
                _config.Database.Host,
                _config.Database.Port,
                _config.Database.Database,
                _config.Database.Username,
                _config.Database.Password);

            _dbHelper.Connect();
            await _apiClient.ResetDatabaseAsync();

            Page.SetDefaultTimeout(_config.UI.ImplicitWait * 1000);
            Page.SetDefaultNavigationTimeout(_config.UI.PageLoadTimeout * 1000);
        }

        [TearDown]
        public async Task Cleanup()
        {
            try
            {
                if (_config?.Cleanup?.Enabled == true)
                {
                    await _apiClient.ResetDatabaseAsync();
                }
            }
            catch
            {
                // Ignore cleanup failures so tests return original failure.
            }
            finally
            {
                _dbHelper?.Disconnect();
            }
        }

        [Test]
        public async Task TestFullPromotionFlowHappyPath()
        {
            var checkoutPage = new CheckoutPage(Page, _config.UI.BaseUrl);
            var promotionCode = $"SPRING25-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

            var promotion = await _apiClient.CreatePromotionAsync(new
            {
                code = promotionCode,
                discountType = "PERCENTAGE",
                discountValue = _config.TestData.ExpectedDiscountPercentage,
                category = "ELECTRONICS",
                maxUses = 10,
                validFrom = DateTime.UtcNow.AddMinutes(-5).ToString("o", CultureInfo.InvariantCulture),
                validUntil = DateTime.UtcNow.AddDays(7).ToString("o", CultureInfo.InvariantCulture)
            });

            _testPromotionId = promotion.PromotionId;

            await checkoutPage.NavigateAsync();
            var originalPrice = await checkoutPage.GetOriginalPriceAsync();
            Assert.AreEqual(_config.TestData.ProductPrice, originalPrice, "Original price should match the UI product pricing.");

            await checkoutPage.ApplyPromoCodeAsync(promotionCode);
            await checkoutPage.VerifyDiscountApplied(_config.TestData.ExpectedDiscountAmount);

            var discountAmount = await checkoutPage.GetDiscountAmountAsync();
            var finalPrice = await checkoutPage.GetFinalPriceAsync();

            Assert.AreEqual(_config.TestData.ExpectedDiscountAmount, discountAmount, "Discount amount displayed should match expected value.");
            Assert.AreEqual(_config.TestData.ExpectedFinalPrice, finalPrice, "Final price displayed should include discount.");

            var orderId = await checkoutPage.PlaceOrderAsync();
            Assert.IsFalse(string.IsNullOrWhiteSpace(orderId), "Order ID should be returned after placing the order.");

            Assert.IsTrue(_dbHelper.VerifyOrderTotals(orderId, _config.TestData.ProductPrice, _config.TestData.ExpectedDiscountAmount, _config.TestData.ExpectedFinalPrice), "Database order totals must match the expected values.");

            var auditLog = _dbHelper.GetAuditLogByOrderId(orderId);
            Assert.AreEqual(_testPromotionId, auditLog.PromotionId, "Audit log must reference the promotion used for the order.");
            Assert.AreEqual(_config.TestData.ExpectedDiscountAmount, auditLog.DiscountApplied, "Audit log discount must match the discount applied.");
        }

        [Test]
        public async Task TestInvalidPromoCode()
        {
            var checkoutPage = new CheckoutPage(Page, _config.UI.BaseUrl);
            await checkoutPage.NavigateAsync();

            await checkoutPage.ApplyPromoCodeAsync("INVALID_CODE_TEST");
            Assert.IsTrue(await checkoutPage.IsErrorDisplayedAsync(), "Invalid promo codes should show an error.");

            var errorMessage = await checkoutPage.GetErrorMessageAsync();
            Assert.That(errorMessage, Does.Contain("Invalid promo code").IgnoreCase);
        }

        [Test]
        public async Task TestExpiredPromoCode()
        {
            var checkoutPage = new CheckoutPage(Page, _config.UI.BaseUrl);
            var promotionCode = $"EXPIRED-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

            var promotion = await _apiClient.CreatePromotionAsync(new
            {
                code = promotionCode,
                discountType = "PERCENTAGE",
                discountValue = _config.TestData.ExpectedDiscountPercentage,
                category = "ELECTRONICS",
                maxUses = 10,
                validFrom = DateTime.UtcNow.AddDays(-10).ToString("o", CultureInfo.InvariantCulture),
                validUntil = DateTime.UtcNow.AddDays(-1).ToString("o", CultureInfo.InvariantCulture)
            });

            _testPromotionId = promotion.PromotionId;

            await checkoutPage.NavigateAsync();
            await checkoutPage.ApplyPromoCodeAsync(promotionCode);
            Assert.IsTrue(await checkoutPage.IsErrorDisplayedAsync(), "Expired promo codes should show an error.");

            var errorMessage = await checkoutPage.GetErrorMessageAsync();
            Assert.That(errorMessage, Does.Contain("expired").Or.Contain("not yet valid"));
        }

        [Test]
        public async Task TestWrongCategoryPromo()
        {
            var checkoutPage = new CheckoutPage(Page, _config.UI.BaseUrl);
            var promotionCode = $"BOOKS-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

            var promotion = await _apiClient.CreatePromotionAsync(new
            {
                code = promotionCode,
                discountType = "PERCENTAGE",
                discountValue = _config.TestData.ExpectedDiscountPercentage,
                category = "BOOKS",
                maxUses = 10,
                validFrom = DateTime.UtcNow.AddMinutes(-5).ToString("o", CultureInfo.InvariantCulture),
                validUntil = DateTime.UtcNow.AddDays(7).ToString("o", CultureInfo.InvariantCulture)
            });

            _testPromotionId = promotion.PromotionId;

            await checkoutPage.NavigateAsync();
            await checkoutPage.ApplyPromoCodeAsync(promotionCode);
            Assert.IsTrue(await checkoutPage.IsErrorDisplayedAsync(), "Wrong-category promo codes should show an error.");

            var errorMessage = await checkoutPage.GetErrorMessageAsync();
            Assert.That(errorMessage, Does.Contain("not valid for ELECTRONICS").IgnoreCase);
        }

        private static TestConfiguration LoadConfiguration()
        {
            var appSettingsPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "appsettings.json");
            if (!File.Exists(appSettingsPath))
            {
                throw new FileNotFoundException("Could not locate appsettings.json in the test output directory.", appSettingsPath);
            }

            var json = File.ReadAllText(appSettingsPath);
            var document = JsonSerializer.Deserialize<ConfigurationRoot>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return document?.TestConfiguration ?? throw new InvalidOperationException("Test configuration could not be loaded.");
        }

        private class ConfigurationRoot
        {
            public TestConfiguration TestConfiguration { get; set; }
        }

        private class TestConfiguration
        {
            public ApiSettings Api { get; set; }
            public UiSettings UI { get; set; }
            public DatabaseSettings Database { get; set; }
            public TestDataSettings TestData { get; set; }
            public CleanupSettings Cleanup { get; set; }
        }

        private class ApiSettings
        {
            public string BaseUrl { get; set; }
        }

        private class UiSettings
        {
            public string BaseUrl { get; set; }
            public int ImplicitWait { get; set; }
            public int PageLoadTimeout { get; set; }
        }

        private class DatabaseSettings
        {
            public string Host { get; set; }
            public int Port { get; set; }
            public string Database { get; set; }
            public string Username { get; set; }
            public string Password { get; set; }
        }

        private class TestDataSettings
        {
            public decimal ProductPrice { get; set; }
            public int ExpectedDiscountPercentage { get; set; }
            public decimal ExpectedDiscountAmount { get; set; }
            public decimal ExpectedFinalPrice { get; set; }
        }

        private class CleanupSettings
        {
            public bool Enabled { get; set; }
            public bool DeleteTestOrders { get; set; }
            public bool DeleteTestPromotions { get; set; }
        }
    }
}
