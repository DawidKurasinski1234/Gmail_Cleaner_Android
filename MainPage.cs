namespace MailCleaner;

public class MainPage : ContentPage
{
    List<SenderGroup> _groups = new();
    readonly CollectionView _list = new() { SelectionMode = SelectionMode.Single };
    readonly Label _status = new() { Text = "Dodaj konto w Ustawieniach, potem Skanuj." };
    readonly ActivityIndicator _spinner = new();
    readonly Button _multiButton;
    readonly Button _allButton;
    readonly Button _actionButton;
    bool _busy;
    bool _multi;

    public MainPage()
    {
        Title = "Sprzątacz poczty";

        _list.ItemTemplate = new DataTemplate(() =>
        {
            var title = new Label { FontAttributes = FontAttributes.Bold, FontSize = 16 };
            title.SetBinding(Label.TextProperty, static (SenderGroup g) => g.Title);
            var details = new Label { FontSize = 12, MaxLines = 4, LineBreakMode = LineBreakMode.TailTruncation };
            details.SetBinding(Label.TextProperty, static (SenderGroup g) => g.Details);
            return new VerticalStackLayout { Padding = new Thickness(0, 10), Children = { title, details } };
        });
        _list.SelectionChanged += async (_, e) =>
        {
            if (_multi)
            {
                UpdateSelectionStatus();
                return;
            }
            if (e.CurrentSelection.FirstOrDefault() is not SenderGroup g) return;
            _list.SelectedItem = null;
            await Run(() => DecideAsync(g));
        };

        _multiButton = MakeButton("Zaznacz kilku", () => { ToggleMulti(); return Task.CompletedTask; });
        _allButton = MakeButton("Zaznacz wszystko", () => { SelectAll(); return Task.CompletedTask; });
        _actionButton = MakeButton("Akcja dla zaznaczonych", () => Run(DecideManyAsync));
        _allButton.IsVisible = false;
        _actionButton.IsVisible = false;

        var buttons = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var b in new[]
        {
            MakeButton("Skanuj", () => Run(ScanAsync)),
            MakeButton("Podpowiedz AI", () => Run(AdviseAsync)),
            _multiButton, _allButton, _actionButton,
            MakeButton("Ustawienia", () => Navigation.PushAsync(new SettingsPage()))
        })
        {
            b.Margin = new Thickness(0, 0, 8, 8);
            buttons.Add(b);
        }

        var grid = new Grid
        {
            Padding = 16,
            RowSpacing = 8,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)
            }
        };
        grid.Add(buttons, 0, 0);
        grid.Add(_status, 0, 1);
        grid.Add(_spinner, 0, 2);
        grid.Add(_list, 0, 3);
        Content = grid;
    }

    static Button MakeButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) => await action();
        return button;
    }

    async Task Run(Func<Task> work)
    {
        if (_busy) return;
        _busy = true;
        _spinner.IsRunning = true;
        try { await work(); }
        catch (Exception ex) { await DisplayAlertAsync("Błąd", ex.Message, "OK"); }
        finally { _busy = false; _spinner.IsRunning = false; }
    }

    void Refresh()
    {
        _list.ItemsSource = null;
        _list.ItemsSource = _groups.ToList();
        _status.Text = $"Nadawców do decyzji: {_groups.Count}";
    }

    async Task ScanAsync()
    {
        var accounts = await Store.AccountsAsync();
        if (accounts.Count == 0) throw new InvalidOperationException("Najpierw dodaj konto w Ustawieniach.");

        _status.Text = "Skanuję...";
        var all = await Task.Run(() => MailService.ScanAsync(accounts));
        var rules = Store.Rules();

        var auto = all.Where(g => rules.GetValueOrDefault(g.Address) == Store.Delete).SelectMany(g => g.Mails).ToList();
        var moved = auto.Count == 0 ? 0 : await Task.Run(() => MailService.TrashAsync(auto, accounts));

        _groups = all.Where(g => !rules.ContainsKey(g.Address)).ToList();
        Refresh();
        if (moved > 0) _status.Text += $". Wg reguł do kosza: {moved}";
    }

    async Task AdviseAsync()
    {
        var key = await Store.ApiKeyAsync();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Wpisz klucz API w Ustawieniach.");
        var batch = _groups.Where(g => g.AiAction is null).Take(40).ToList();
        if (batch.Count == 0) return;

        _status.Text = "Pytam AI...";
        await AiAdvisor.AdviseAsync(batch, key);
        Refresh();
    }

    void ToggleMulti()
    {
        _multi = !_multi;
        _list.SelectedItem = null;
        _list.SelectionMode = _multi ? SelectionMode.Multiple : SelectionMode.Single;
        _multiButton.Text = _multi ? "Zakończ zaznaczanie" : "Zaznacz kilku";
        _allButton.IsVisible = _actionButton.IsVisible = _multi;
        _status.Text = _multi ? "Stukaj nadawców, żeby ich zaznaczyć." : $"Nadawców do decyzji: {_groups.Count}";
    }

    void SelectAll()
    {
        _list.SelectedItems.Clear();
        foreach (var g in _groups) _list.SelectedItems.Add(g);
    }

    void UpdateSelectionStatus()
    {
        var selected = _list.SelectedItems.OfType<SenderGroup>().ToList();
        _status.Text = $"Zaznaczono: {selected.Count} nadawców ({selected.Sum(g => g.Mails.Count)} maili)";
    }

    async Task DecideManyAsync()
    {
        var selected = _list.SelectedItems.OfType<SenderGroup>().ToList();
        if (selected.Count == 0)
        {
            await DisplayAlertAsync("Zaznaczanie", "Najpierw zaznacz nadawców.", "OK");
            return;
        }

        const string keep = "Zostaw (nie pytaj więcej)";
        const string delete = "Usuń te maile";
        const string always = "Usuwaj zawsze";

        var total = selected.Sum(g => g.Mails.Count);
        var choice = await DisplayActionSheetAsync($"Zaznaczeni: {selected.Count} ({total} maili)", "Anuluj", null, keep, delete, always);

        if (choice == keep)
        {
            foreach (var g in selected) Store.SetRule(g.Address, Store.Keep);
        }
        else if (choice is delete or always)
        {
            var names = string.Join("\n", selected.Take(10).Select(g => $"{g.Mails.Count} × {g.Address}"));
            if (selected.Count > 10) names += $"\n… i {selected.Count - 10} więcej";
            if (!await DisplayAlertAsync($"Do kosza: {total} maili", names, "Przenieś", "Anuluj")) return;

            var accounts = await Store.AccountsAsync();
            var mails = selected.SelectMany(g => g.Mails).ToList();
            await Task.Run(() => MailService.TrashAsync(mails, accounts));
            if (choice == always)
                foreach (var g in selected) Store.SetRule(g.Address, Store.Delete);
        }
        else return;

        foreach (var g in selected) _groups.Remove(g);
        Refresh();
    }

    async Task DecideAsync(SenderGroup g)
    {
        const string keep = "Zostaw (nie pytaj więcej)";
        const string delete = "Usuń te maile";
        const string always = "Usuwaj zawsze";
        const string unsubscribe = "Wypisz i usuń";

        var options = new List<string> { keep, delete, always };
        // Przy spamie nie klikamy linków: potwierdziłoby to, że adres działa.
        if (g.UnsubscribeUrl is not null && g.AiAction != "SPAM") options.Add(unsubscribe);

        var choice = await DisplayActionSheetAsync($"{g.Address} ({g.Mails.Count})", "Anuluj", null, options.ToArray());

        if (choice == keep)
        {
            Store.SetRule(g.Address, Store.Keep);
        }
        else if (choice is delete or always or unsubscribe)
        {
            var sample = string.Join("\n", g.Subjects);
            if (!await DisplayAlertAsync($"Do kosza: {g.Mails.Count}", sample, "Przenieś", "Anuluj")) return;

            if (choice == unsubscribe) await MailService.UnsubscribeAsync(g);
            var accounts = await Store.AccountsAsync();
            await Task.Run(() => MailService.TrashAsync(g.Mails, accounts));
            if (choice == always) Store.SetRule(g.Address, Store.Delete);
        }
        else return;

        _groups.Remove(g);
        Refresh();
    }
}