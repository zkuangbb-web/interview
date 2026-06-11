using Microsoft.Playwright;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EcommerceTests.PageObjects
{
    public class CheckoutPage
    {
        private readonly IPage _page;
        private readonly string _baseUrl;

        private ILocator PromoCodeInput => _page.Locator("#promo-code");
        private ILocator ApplyPromoButton => _page.Locator("#apply-promo");
        private ILocator OriginalPrice => _page.Locator(".original-price");
        private ILocator DiscountAmount => _page.Locator(".discount-amount");
        private ILocator FinalPrice => _page.Locator(".final-price");
        private ILocator PlaceOrderButton => _page.Locator("#place-order");
        private ILocator OrderNumber => _page.Locator(".order-number");
        private ILocator ErrorMessage => _page.Locator(".error-message");
        private ILocator PromoMessage => _page.Locator("#promo-message");

        public CheckoutPage(IPage page, string baseUrl)
        {
            _page = page;
            _baseUrl = baseUrl.TrimEnd('/');
        }

        public async Task NavigateAsync()
        {
            await _page.GotoAsync(_baseUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 30000
            });

            await PromoCodeInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
        }

        public async Task ApplyPromoCodeAsync(string code)
        {
            await PromoCodeInput.FillAsync(code);
            await ApplyPromoButton.ClickAsync();
            await PromoMessage.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
        }

        public async Task<decimal> GetOriginalPriceAsync()
        {
            var text = await OriginalPrice.TextContentAsync() ?? string.Empty;
            return ParsePrice(text);
        }

        public async Task<decimal> GetDiscountAmountAsync()
        {
            var text = await DiscountAmount.TextContentAsync() ?? string.Empty;
            return ParsePrice(text);
        }

        public async Task<decimal> GetFinalPriceAsync()
        {
            var text = await FinalPrice.TextContentAsync() ?? string.Empty;
            return ParsePrice(text);
        }

        public async Task VerifyDiscountApplied(decimal expectedDiscount)
        {
            var discount = await GetDiscountAmountAsync();
            if (discount != expectedDiscount)
            {
                throw new InvalidOperationException($"Expected discount {expectedDiscount}, but found {discount}.");
            }
        }

        public async Task<string> PlaceOrderAsync()
        {
            await PlaceOrderButton.ClickAsync();
            await _page.Locator("#confirmation-view").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
            return (await OrderNumber.TextContentAsync())?.Trim() ?? string.Empty;
        }

        public async Task<bool> IsErrorDisplayedAsync()
        {
            return await ErrorMessage.CountAsync() > 0 && await ErrorMessage.IsVisibleAsync();
        }

        public async Task<string> GetErrorMessageAsync()
        {
            return (await ErrorMessage.TextContentAsync())?.Trim() ?? string.Empty;
        }

        private static decimal ParsePrice(string priceText)
        {
            var cleaned = Regex.Replace(priceText, "[^0-9.-]", string.Empty);
            return decimal.TryParse(cleaned, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result)
                ? Math.Abs(result)
                : 0m;
        }
    }
}
