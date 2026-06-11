using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System;
using System.Globalization;

namespace EcommerceTests.Integration
{
    [TestFixture]
    public class CheckoutTests : PageTest
    {
        [Test]
        public async Task TestCheckoutProcessWithDiscount()
        {
            const string baseUrl = "https://staging.example-shop.com";
            const string discountCode = "SAVE20";

            await Page.GotoAsync($"{baseUrl}/products/laptop-pro", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle
            });

            var addToCartBtn = Page.Locator("#add-to-cart");
            await addToCartBtn.ClickAsync();

            await Page.Locator(".cart-count").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });

            await Page.GotoAsync($"{baseUrl}/cart", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle
            });

            var priceElement = Page.Locator(".cart-total");
            var priceText = await priceElement.TextContentAsync();
            var originalPrice = double.Parse(priceText.Replace("$", "").Replace(",", "").Trim(), CultureInfo.InvariantCulture);

            Console.WriteLine($"Original price: {originalPrice}");

            await Page.Locator("#checkout-button").ClickAsync();
            await Page.Locator("#first-name").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });

            await Page.Locator("#first-name").FillAsync("John");
            await Page.Locator("#last-name").FillAsync("Smith");
            await Page.Locator("#email").FillAsync("john.smith@example.com");
            await Page.Locator("#address").FillAsync("123 Main Street");
            await Page.Locator("#city").FillAsync("New York");
            await Page.Locator("#postal-code").FillAsync("10001");

            await Page.Locator("#discount-code").FillAsync(discountCode);
            await Page.Locator("#apply-discount").ClickAsync();

            await Page.Locator(".discount-loading").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 15000
            });

            var discountBadge = Page.Locator(".discount-badge");
            await discountBadge.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });

            var finalPriceElement = Page.Locator(".final-price");
            await finalPriceElement.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });

            var finalPriceText = await finalPriceElement.TextContentAsync();
            var finalPrice = double.Parse(finalPriceText.Replace("$", "").Replace(",", "").Trim(), CultureInfo.InvariantCulture);

            Console.WriteLine($"Final price: {finalPrice}");

            var expectedPrice = Math.Round(originalPrice * 0.8, 2);
            Assert.That(finalPrice, Is.EqualTo(expectedPrice).Within(1.0),
                $"Expected price around {expectedPrice} but got {finalPrice}");

            var badgeText = (await discountBadge.TextContentAsync())?.Trim();
            Assert.AreEqual("-20%", badgeText,
                $"Expected discount badge '-20%' but got '{badgeText}'");

            await Page.Locator("#payment-method-card").ClickAsync();
            await Page.Locator("#card-number").FillAsync("4111111111111111");
            await Page.Locator("#card-expiry").FillAsync("12/25");
            await Page.Locator("#card-cvc").FillAsync("123");

            await Page.Locator("#place-order").ClickAsync();
            await Page.WaitForURLAsync("**/order-confirmation", new PageWaitForURLOptions
            {
                Timeout = 15000
            });

            var successMsg = await Page.Locator(".success-message").TextContentAsync();
            Assert.IsTrue(successMsg?.Contains("Thank you for your order") == true);
        }
    }
}
