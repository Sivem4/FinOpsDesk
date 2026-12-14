using Microsoft.Playwright;

namespace FinOpsDesk.E2ETests;

[Collection(E2ECollection.Name)]
public sealed class ResponsiveFormTests
{
    [Theory]
    [InlineData("Payment reference", "Search bank transactions")]
    [InlineData("Invoice number", "Search invoices")]
    public async Task Lookup_validation_keeps_both_search_buttons_in_place(string field, string action)
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await page.SetViewportSizeAsync(1216, 960);
            E2EWorkspace.WritePairs(host.FixtureDirectory, 1);
            await host.SignInAsync();
            await E2EWorkspace.ImportAsync(page, host.FixtureDirectory, 1);
            await page.GetByRole(AriaRole.Link, new() { Name = "Reconciliation", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Choose records" }).ClickAsync();
            ILocator dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Choose records" });
            foreach (string table in new[] { "Invoices", "Bank transactions" })
            {
                ILocator select = dialog.GetByRole(AriaRole.Table, new() { Name = table, Exact = true })
                    .GetByRole(AriaRole.Button);
                await Assertions.Expect(select).ToHaveAttributeAsync("aria-pressed", "false");
            }

            ILocator invoices = dialog.GetByRole(AriaRole.Button, new() { Name = "Search invoices", Exact = true });
            ILocator banks = dialog.GetByRole(AriaRole.Button, new() { Name = "Search bank transactions", Exact = true });
            await WaitForLayoutAsync(page);
            bool invoiceLabelFits = await EmptyLabelFitsAsync(dialog, "Invoice number");
            bool bankLabelFits = await EmptyLabelFitsAsync(dialog, "Payment reference");
            LocatorBoundingBoxResult invoiceBefore = await BoxAsync(invoices);
            LocatorBoundingBoxResult bankBefore = await BoxAsync(banks);
            float heightBefore = (await BoxAsync(dialog)).Height;

            await dialog.GetByRole(AriaRole.Textbox, new() { Name = field, Exact = true }).FillAsync(new string('a', 500));
            await dialog.GetByRole(AriaRole.Button, new() { Name = action, Exact = true }).ClickAsync();
            await Assertions.Expect(dialog.GetByText("Use 1 to 256 characters.", new() { Exact = true })).ToBeVisibleAsync();
            await WaitForLayoutAsync(page);

            RequireStablePosition("Search invoices", invoiceBefore, await BoxAsync(invoices));
            RequireStablePosition("Search bank transactions", bankBefore, await BoxAsync(banks));
            Assert.InRange(Math.Abs((await BoxAsync(dialog)).Height - heightBefore), 0f, 1f);
            Assert.True(invoiceLabelFits, "Invoice number must be fully visible before focus.");
            Assert.True(bankLabelFits, "Payment reference must be fully visible before focus.");
            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        });
    }

    [Theory]
    [InlineData(900)]
    [InlineData(600)]
    public async Task Review_case_filter_labels_fit_at_double_text_size(int width)
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await page.SetViewportSizeAsync(width, 960);
            await host.SignInAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Review cases", Exact = true }).ClickAsync();
            ILocator filters = page.Locator("form").Filter(new()
            {
                Has = page.GetByRole(AriaRole.Button, new() { Name = "Apply filters", Exact = true }),
            });
            await Assertions.Expect(filters).ToBeVisibleAsync();
            string original = await page.EvaluateAsync<string>("document.documentElement.style.fontSize");
            try
            {
                await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
                await WaitForLayoutAsync(page);
                Assert.True(await EmptyLabelFitsAsync(filters, "Invoice id"), "Invoice id is clipped.");
                Assert.True(await EmptyLabelFitsAsync(filters, "Bank transaction id"), "Bank transaction id is clipped.");
            }
            finally
            {
                await page.EvaluateAsync("size => document.documentElement.style.fontSize = size", original);
            }

            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        });
    }

    private static Task WaitForLayoutAsync(IPage page) => page.EvaluateAsync("""
        async () => {
            await document.fonts.ready;
            await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
        }
        """);

    private static Task<bool> EmptyLabelFitsAsync(ILocator scope, string name) =>
        scope.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true }).EvaluateAsync<bool>("""
            input => {
                const label = input.labels[0];
                return input.value === '' && !input.matches(':focus') &&
                    label.checkVisibility() && label.dataset.shrink === 'false' &&
                    label.clientWidth > 0 && label.scrollWidth <= label.clientWidth + 1;
            }
            """);

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("Expected a visible element.");

    private static void RequireStablePosition(string name, LocatorBoundingBoxResult before, LocatorBoundingBoxResult after)
    {
        float dx = after.X - before.X;
        float dy = after.Y - before.Y;
        Assert.True(Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1, $"{name} moved by ({dx}, {dy}) CSS pixels.");
    }
}
