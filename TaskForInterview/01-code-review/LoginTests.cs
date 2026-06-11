using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System.Threading.Tasks;

namespace EcommerceTests
{
    [TestFixture]
    public class LoginTests : PageTest
    {
        private const string BaseUrl = "https://example-shop.com";
        private const string Email = "test@example.com";
        private const string Password = "Password123!";

        private ILocator EmailInput => Page.Locator("#email");
        private ILocator PasswordInput => Page.Locator("#password");
        private ILocator SubmitButton => Page.Locator("button[type='submit'], button");
        private ILocator ErrorMessage => Page.Locator(".error-message");

        [SetUp]
        public void Setup()
        {
            Page.SetDefaultTimeout(10000);
            Page.SetDefaultNavigationTimeout(30000);
        }

        private async Task NavigateToLoginAsync()
        {
            await Page.GotoAsync($"{BaseUrl}/login", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle
            });

            await EmailInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        }

        private async Task DoLoginAsync(string email, string password)
        {
            await EmailInput.FillAsync(email);
            await PasswordInput.FillAsync(password);
            await SubmitButton.ClickAsync();
        }

        [Test]
        public async Task UserCanLoginWithValidCredentials()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, Password);
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });

            var userName = await Page.Locator(".user-name").TextContentAsync();
            Assert.AreEqual("Test User", userName?.Trim());
        }

        [Test]
        public async Task LoginFailsWithInvalidPassword()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, "wrongpassword");

            await ErrorMessage.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
            var errorMsg = (await ErrorMessage.TextContentAsync())?.Trim() ?? string.Empty;
            Assert.IsTrue(errorMsg.Contains("Invalid"), "Invalid password should show an error message.");
        }

        [Test]
        public async Task LoginFailsWithEmptyFields()
        {
            await NavigateToLoginAsync();
            await SubmitButton.ClickAsync();

            var emailError = await Page.Locator("#email-error").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
            var passwordError = await Page.Locator("#password-error").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });

            Assert.IsTrue(await emailError.IsVisibleAsync());
            Assert.IsTrue(await passwordError.IsVisibleAsync());
        }

        [Test]
        public async Task RememberMeCheckboxWorks()
        {
            await NavigateToLoginAsync();
            await EmailInput.FillAsync(Email);
            await PasswordInput.FillAsync(Password);
            await Page.Locator("#remember-me").CheckAsync();

            await SubmitButton.ClickAsync();
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });

            var newPage = await Page.Context.NewPageAsync();
            await newPage.GotoAsync($"{BaseUrl}/dashboard", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.That(newPage.Url, Does.Contain("/dashboard"));
        }

        [Test]
        public async Task UserCanLogout()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, Password);
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });

            await Page.Locator(".logout-button").ClickAsync();
            await Page.WaitForURLAsync("**/login", new PageWaitForURLOptions { Timeout = 10000 });

            await Page.GotoAsync($"{BaseUrl}/dashboard", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.That(Page.Url, Does.Contain("/login"));
        }

        [Test]
        public async Task PasswordFieldShouldBeMasked()
        {
            await NavigateToLoginAsync();
            var fieldType = await PasswordInput.GetAttributeAsync("type");
            Assert.AreEqual("password", fieldType);
        }

        [Test]
        public async Task ForgotPasswordLinkWorks()
        {
            await NavigateToLoginAsync();
            await Page.Locator("a[href*='forgot-password'], text=Forgot Password").ClickAsync();
            await Page.WaitForURLAsync("**/forgot-password", new PageWaitForURLOptions { Timeout = 10000 });
            Assert.IsTrue(Page.Url.Contains("forgot-password"));
        }

        [Test]
        public async Task SqlInjectionAttemptShouldFail()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync("admin' OR '1'='1", "admin' OR '1'='1");
            await Page.WaitForURLAsync("**/login", new PageWaitForURLOptions { Timeout = 10000 });
            Assert.That(Page.Url, Does.Contain("/login"));
        }

        [Test]
        public async Task TestLoginWithSpacesInPassword()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, "Password 123!");
            await ErrorMessage.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
            var errorMsg = await ErrorMessage.TextContentAsync();
            Assert.IsNotNull(errorMsg);
        }

        [Test]
        public async Task TestMultipleLoginAttempts()
        {
            for (int i = 0; i < 3; i++)
            {
                await NavigateToLoginAsync();
                await DoLoginAsync(Email, "wrongpass" + i);
                await ErrorMessage.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
            }

            await NavigateToLoginAsync();
            await DoLoginAsync(Email, Password);
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });
            Assert.That(Page.Url, Does.Contain("/dashboard"));
        }

        [Test]
        public async Task LoginWithEnterKey()
        {
            await NavigateToLoginAsync();
            await EmailInput.FillAsync(Email);
            await PasswordInput.FillAsync(Password);
            await PasswordInput.PressAsync("Enter");
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });
            Assert.That(Page.Url, Does.Contain("/dashboard"));
        }

        [Test]
        public async Task TestSessionTimeout()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, Password);
            await Page.WaitForURLAsync("**/dashboard", new PageWaitForURLOptions { Timeout = 15000 });

            await Page.WaitForTimeoutAsync(5000);
            await Page.GotoAsync($"{BaseUrl}/dashboard", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.That(Page.Url, Does.Contain("/dashboard"));
        }

        [Test]
        public async Task LoginButtonShouldBeDisabledWhileLoading()
        {
            await NavigateToLoginAsync();
            await DoLoginAsync(Email, Password);
            Assert.IsTrue(await SubmitButton.IsDisabledAsync(), "Login button should be disabled while request is in progress.");
        }

        [TearDown]
        public async Task Cleanup()
        {
            // No cleanup required in current test design.
        }
    }
}
