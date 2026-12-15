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
            await NavigateAsync(page, "Reconciliation");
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

            await page.SetViewportSizeAsync(390, 960);
            await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
            await WaitForLayoutAsync(page);
            string otherField = field == "Invoice number" ? "Payment reference" : "Invoice number";
            Assert.True(await EmptyLabelFitsAsync(dialog, otherField), $"{otherField} is clipped at double text size.");
            Assert.True(await dialog.EvaluateAsync<bool>("dialog => dialog.scrollWidth <= dialog.clientWidth"));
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
            await NavigateAsync(page, "Review cases");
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

            await page.SetViewportSizeAsync(width, 1440);
            ILocator apply = filters.GetByRole(AriaRole.Button, new() { Name = "Apply filters", Exact = true });
            await filters.GetByRole(AriaRole.Textbox, new() { Name = "Invoice id", Exact = true }).FillAsync("invalid");
            await WaitForLayoutAsync(page);
            LocatorBoundingBoxResult before = await BoxAsync(apply);
            await apply.ClickAsync();
            await Assertions.Expect(filters.GetByText("Enter a real invoice id, or leave the field empty.")).ToBeVisibleAsync();
            await WaitForLayoutAsync(page);
            RequireStablePosition("Apply filters", before, await BoxAsync(apply));
            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        });
    }

    [Fact]
    public async Task Workspace_navigation_stays_stable_and_compact_navigation_preserves_the_draft()
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await page.SetViewportSizeAsync(1274, 820);
            await host.SignInAsync();
            ILocator banner = page.GetByRole(AriaRole.Banner);
            ILocator navigation = page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
            ILocator review = navigation.GetByRole(AriaRole.Link, new() { Name = "Review cases", Exact = true });
            ILocator disputes = navigation.GetByRole(AriaRole.Link, new() { Name = "Allocation disputes", Exact = true });
            await WaitForLayoutAsync(page);
            Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollHeight > innerHeight"));
            LocatorBoundingBoxResult reviewBefore = await BoxAsync(review);
            LocatorBoundingBoxResult disputesBefore = await BoxAsync(disputes);
            Assert.InRange((await BoxAsync(banner)).Height, 63f, 65f);

            E2EWorkspace.WritePairs(host.FixtureDirectory, 1);
            await E2EWorkspace.ImportAsync(page, host.FixtureDirectory, 1);
            await NavigateAsync(page, "Review cases");
            ILocator note = page.GetByLabel("Opening note", new() { Exact = true });
            await note.FillAsync("Unsaved draft");
            await WaitForLayoutAsync(page);
            Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollHeight > innerHeight"));
            await Assertions.Expect(review).ToHaveAttributeAsync("aria-current", "page");
            RequireStablePosition("Review cases", reviewBefore, await BoxAsync(review));
            RequireStablePosition("Allocation disputes", disputesBefore, await BoxAsync(disputes));
            Assert.InRange((await BoxAsync(banner)).Height, 63f, 65f);

            ILocator menu = page.GetByRole(AriaRole.Button, new() { Name = "Open navigation", Exact = true });
            foreach (int width in new[] { 3440, 1920, 1440, 1216, 1200, 1199, 900, 600, 390 })
            {
                await page.SetViewportSizeAsync(width, width == 3440 ? 1440 : 820);
                await Assertions.Expect(menu).ToHaveCountAsync(width < 1200 ? 1 : 0);
                await Assertions.Expect(navigation).ToHaveCountAsync(width < 1200 ? 0 : 1);
                await Assertions.Expect(note).ToHaveValueAsync("Unsaved draft");
                await WaitForLayoutAsync(page);
                Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
                    $"The workspace overflows horizontally at {width}px.");
                Assert.InRange((await BoxAsync(note)).Width, 1f, 704f);
            }

            await menu.PressAsync("Enter");
            await Assertions.Expect(review).ToHaveAttributeAsync("aria-current", "page");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(navigation).ToHaveCountAsync(0);
            await Assertions.Expect(menu).ToBeFocusedAsync();
            await NavigateAsync(page, "Invoices");
            await Assertions.Expect(page.GetByRole(AriaRole.Main)).ToBeFocusedAsync();
            await Assertions.Expect(banner.GetByText("Invoices", new() { Exact = true })).ToBeVisibleAsync();
            await menu.ClickAsync();
            await Assertions.Expect(navigation).ToBeVisibleAsync();
            await page.GoBackAsync();
            await Assertions.Expect(navigation).ToHaveCountAsync(0);
            await Assertions.Expect(banner.GetByText("Review cases", new() { Exact = true })).ToBeVisibleAsync();
            await page.GoForwardAsync();
            await Assertions.Expect(banner.GetByText("Invoices", new() { Exact = true })).ToBeVisibleAsync();
            ILocator table = page.GetByRole(AriaRole.Table, new() { Name = "Invoices", Exact = true });
            await Assertions.Expect(table).ToBeVisibleAsync();
            Assert.True(await table.EvaluateAsync<bool>("table => table.parentElement.scrollWidth > table.parentElement.clientWidth"));
            Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
            await page.SetViewportSizeAsync(3440, 1440);
            await Assertions.Expect(navigation).ToBeVisibleAsync();
            await WaitForLayoutAsync(page);
            Assert.InRange((await BoxAsync(table)).Width, 1900f, 2100f);
            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        });
    }

    [Fact]
    public async Task Compact_navigation_keeps_the_scroll_position_and_returns_keyboard_focus()
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await host.SignInAsync();
            await OpenEmptyReviewCasesAsync(page);
            ILocator note = page.GetByLabel("Opening note", new() { Exact = true });
            await note.FillAsync("Unsaved draft");
            ILocator menu = page.GetByRole(AriaRole.Button, new() { Name = "Open navigation", Exact = true });
            ILocator close = page.GetByRole(AriaRole.Button, new() { Name = "Close navigation", Exact = true });
            foreach (int width in new[] { 390, 900, 1199 })
            {
                await page.SetViewportSizeAsync(width, 700);
                await Assertions.Expect(menu).ToBeVisibleAsync();
                await WaitForLayoutAsync(page);
                await page.EvaluateAsync("window.scrollTo(0, document.documentElement.scrollHeight)");
                float start = await ScrollYAsync(page);
                Assert.True(start > 0);
                LocatorBoundingBoxResult trigger = await BoxAsync(menu);
                foreach (string dismissal in new[] { "Escape", "Close", "Backdrop", "Keyboard" })
                {
                    Assert.InRange(Math.Abs(await ScrollYAsync(page) - start), 0f, 1f);
                    if (dismissal == "Keyboard")
                    {
                        await page.Keyboard.PressAsync("Enter");
                    }
                    else
                    {
                        // A locator click can scroll the sticky trigger before the actual pointer event.
                        await page.Mouse.ClickAsync(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2);
                    }

                    await Assertions.Expect(close).ToBeVisibleAsync();
                    await WaitForLayoutAsync(page);
                    Assert.InRange(Math.Abs(await ScrollYAsync(page) - start), 0f, 1f);
                    Assert.True(await page.EvaluateAsync<bool>("""
                        [document.documentElement, document.body].some(el => getComputedStyle(el).overflowY === 'hidden')
                        """));
                    if (dismissal == "Close")
                    {
                        await close.ClickAsync();
                    }
                    else if (dismissal == "Backdrop")
                    {
                        await page.Mouse.ClickAsync(width - 32, 350);
                    }
                    else
                    {
                        await page.Keyboard.PressAsync("Escape");
                    }

                    await Assertions.Expect(close).ToHaveCountAsync(0);
                    await Assertions.Expect(menu).ToBeFocusedAsync();
                    await WaitForLayoutAsync(page);
                    Assert.InRange(Math.Abs(await ScrollYAsync(page) - start), 0f, 1f);
                    await Assertions.Expect(note).ToHaveValueAsync("Unsaved draft");
                }
            }

            await page.SetViewportSizeAsync(390, 700);
            await NavigateAsync(page, "Allocation disputes");
            await Assertions.Expect(page.GetByRole(AriaRole.Main)).ToBeFocusedAsync();
            Assert.Equal(0f, await ScrollYAsync(page));
            await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
            await WaitForLayoutAsync(page);
            ILocator field = page.GetByRole(AriaRole.Textbox, new() { Name = "Allocation id", Exact = true });
            await page.GetByRole(AriaRole.Button, new() { Name = "Apply filter", Exact = true }).FocusAsync();
            await page.EvaluateAsync("window.scrollTo(0, document.documentElement.scrollHeight)");
            await page.Keyboard.PressAsync("Shift+Tab");
            await Assertions.Expect(field).ToBeFocusedAsync();
            await WaitForLayoutAsync(page);
            Assert.True((await BoxAsync(field)).Y >= (await BoxAsync(page.GetByRole(AriaRole.Banner))).Height - 1);
            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        }, classicScrollbars: true);
    }

    [Fact]
    public async Task Compact_navigation_follows_filter_history_and_transfers_focus_on_resize()
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await page.SetViewportSizeAsync(390, 700);
            await host.SignInAsync();
            await OpenEmptyReviewCasesAsync(page);
            ILocator note = page.GetByLabel("Opening note", new() { Exact = true });
            await note.FillAsync("Unsaved draft");
            ILocator menu = page.GetByRole(AriaRole.Button, new() { Name = "Open navigation", Exact = true });
            ILocator current = page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
                .GetByRole(AriaRole.Link, new() { Name = "Review cases", Exact = true });
            await menu.ClickAsync();
            await current.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(menu).ToBeFocusedAsync();

            await page.GetByRole(AriaRole.Combobox, new() { Name = "Status" }).ClickAsync();
            await page.GetByRole(AriaRole.Option, new() { Name = "Open", Exact = true }).ClickAsync();
            ILocator apply = page.GetByRole(AriaRole.Button, new() { Name = "Apply filters", Exact = true });
            await apply.ClickAsync();
            await page.WaitForURLAsync("**/review-cases?*status=Open*");
            await Assertions.Expect(apply).ToBeFocusedAsync();
            Assert.True(await ScrollYAsync(page) > 0);
            foreach (bool back in new[] { true, false })
            {
                await menu.ClickAsync();
                await current.FocusAsync();
                if (back)
                {
                    await page.GoBackAsync();
                }
                else
                {
                    await page.GoForwardAsync();
                }

                await Assertions.Expect(menu).ToBeFocusedAsync();
                await Assertions.Expect(current).ToHaveCountAsync(0);
                Assert.Equal(!back, page.Url.Contains("status=Open", StringComparison.Ordinal));
            }

            await menu.ClickAsync();
            await current.FocusAsync();
            ILocator drawer = page.GetByRole(AriaRole.Dialog, new() { Name = "Navigation", IncludeHidden = true });
            await Assertions.Expect(drawer).ToBeVisibleAsync();
            await page.SetViewportSizeAsync(1200, 700);
            // While the drawer is open, its trigger is already hidden from the accessibility tree.
            await Assertions.Expect(drawer).ToHaveCountAsync(0);
            await Assertions.Expect(menu).ToHaveCountAsync(0);
            await Assertions.Expect(current).ToHaveAttributeAsync("aria-current", "page");
            await Assertions.Expect(current).ToBeFocusedAsync();
            await note.FocusAsync();
            await Assertions.Expect(note).ToBeFocusedAsync();
            await page.SetViewportSizeAsync(1199, 700);
            await Assertions.Expect(menu).ToBeVisibleAsync();
            await Assertions.Expect(note).ToBeFocusedAsync();
            await Assertions.Expect(note).ToHaveValueAsync("Unsaved draft");
            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        });
    }

    private static async Task OpenEmptyReviewCasesAsync(IPage page)
    {
        await NavigateAsync(page, "Review cases");
        // Both reads affect the form position or the available scroll range.
        await Assertions.Expect(page.GetByText("This organization has no persisted review cases.")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("No review cases are in this organization yet.")).ToBeVisibleAsync();
    }

    private static Task<float> ScrollYAsync(IPage page) => page.EvaluateAsync<float>("window.scrollY");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Status_popup_keeps_the_filter_grid_and_actions_in_place(bool classicScrollbars)
    {
        await E2ETestRun.RunAsync(TimeSpan.FromSeconds(240), async host =>
        {
            IPage page = host.Page;
            await host.SignInAsync();
            await OpenEmptyReviewCasesAsync(page);
            ILocator status = page.GetByRole(AriaRole.Combobox, new() { Name = "Status" });
            // The modal hides background controls from the accessibility tree while open.
            ILocator apply = page.GetByRole(AriaRole.Button, new() { Name = "Apply filters", Exact = true, IncludeHidden = true });
            ILocator list = page.GetByRole(AriaRole.Listbox, new() { IncludeHidden = true });
            await page.SetViewportSizeAsync(900, 700);
            await Assertions.Expect(status).ToBeVisibleAsync();
            await WaitForLayoutAsync(page);
            int gutter = await page.EvaluateAsync<int>("innerWidth - document.documentElement.clientWidth");
            if (classicScrollbars)
            {
                Assert.True(gutter > 0, "The classic scrollbar scenario requires a nonzero gutter.");
            }

            // Place the form just above each container threshold using the actual gutters and root font.
            float rem = await page.EvaluateAsync<float>("parseFloat(getComputedStyle(document.documentElement).fontSize)");
            float outside = 900 - await apply.EvaluateAsync<float>("button => button.form.getBoundingClientRect().width");
            int Near(int threshold) => (int)Math.Ceiling(outside + threshold * rem + Math.Max(1, gutter / 2));
            foreach (int width in new[] { Near(42), Near(53), 1274 })
            {
                await page.SetViewportSizeAsync(width, 700);
                await WaitForLayoutAsync(page);
                await status.EvaluateAsync("field => field.scrollIntoView({ block: 'center' })");
                await WaitForLayoutAsync(page);
                Assert.True(await ScrollYAsync(page) > 0);
                FilterLayout before = await MeasureFilterAsync(apply);
                string choice = width == Near(53) ? "Resolved" : "Open";
                foreach (bool select in new[] { false, true })
                {
                    await status.ClickAsync();
                    await Assertions.Expect(list).ToBeVisibleAsync();
                    await WaitForLayoutAsync(page);
                    RequireStableFilter(before, await MeasureFilterAsync(apply));
                    if (select)
                    {
                        await list.GetByRole(AriaRole.Option, new() { Name = choice, Exact = true }).ClickAsync();
                    }
                    else
                    {
                        await page.Keyboard.PressAsync("Escape");
                    }

                    await Assertions.Expect(list).ToHaveCountAsync(0);
                    await Assertions.Expect(status).ToBeFocusedAsync();
                    if (select)
                    {
                        await Assertions.Expect(status).ToHaveTextAsync(choice);
                    }
                    await WaitForLayoutAsync(page);
                    RequireStableFilter(before, await MeasureFilterAsync(apply));
                }
            }

            host.AssertBrowserIsQuiet(allowAbortedRequests: true);
        }, classicScrollbars);
    }

    private sealed record FilterLayout(float Width, int Columns, LocatorBoundingBoxResult Button);

    private static async Task<FilterLayout> MeasureFilterAsync(ILocator apply) => new(
        await apply.EvaluateAsync<float>("button => button.form.getBoundingClientRect().width"),
        await apply.EvaluateAsync<int>("button => getComputedStyle(button.form).gridTemplateColumns.split(' ').length"),
        await BoxAsync(apply));

    private static void RequireStableFilter(FilterLayout before, FilterLayout after)
    {
        Assert.InRange(Math.Abs(after.Width - before.Width), 0f, 1f);
        Assert.Equal(before.Columns, after.Columns);
        RequireStablePosition("Apply filters", before.Button, after.Button);
        Assert.InRange(Math.Abs(after.Button.Width - before.Button.Width), 0f, 1f);
        Assert.InRange(Math.Abs(after.Button.Height - before.Button.Height), 0f, 1f);
    }

    private static async Task NavigateAsync(IPage page, string name)
    {
        ILocator menu = page.GetByRole(AriaRole.Button, new() { Name = "Open navigation", Exact = true });
        if (await menu.IsVisibleAsync())
        {
            await menu.ClickAsync();
        }

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
            .GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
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
