namespace MailCleaner;

public class SettingsPage : ContentPage
{
    readonly Label _accounts = new();
    readonly Entry _email = new() { Placeholder = "adres@gmail.com", Keyboard = Keyboard.Email };
    readonly Entry _password = new() { Placeholder = "hasło do aplikacji (16 znaków)", IsPassword = true };
    readonly Entry _key = new() { Placeholder = "klucz API Claude (opcjonalnie)", IsPassword = true };

    public SettingsPage()
    {
        Title = "Ustawienia";

        var add = new Button { Text = "Sprawdź i dodaj konto" };
        add.Clicked += async (_, _) =>
        {
            var email = _email.Text?.Trim().ToLowerInvariant() ?? "";
            var password = _password.Text?.Replace(" ", "") ?? "";
            if (email == "" || password == "") return;
            add.IsEnabled = false;
            try
            {
                using (await MailService.ConnectAsync(email, password)) { }
                var all = await Store.AccountsAsync();
                all[email] = password;
                await Store.SaveAccountsAsync(all);
                _email.Text = _password.Text = "";
                await ShowAccountsAsync();
            }
            catch (Exception ex) { await DisplayAlertAsync("Nie udało się", ex.Message, "OK"); }
            finally { add.IsEnabled = true; }
        };

        var remove = new Button { Text = "Usuń konto z aplikacji" };
        remove.Clicked += async (_, _) =>
        {
            var all = await Store.AccountsAsync();
            var choice = await DisplayActionSheetAsync("Które konto?", "Anuluj", null, all.Keys.ToArray());
            if (choice is null || !all.Remove(choice)) return;
            await Store.SaveAccountsAsync(all);
            await ShowAccountsAsync();
        };

        var saveKey = new Button { Text = "Zapisz klucz" };
        saveKey.Clicked += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_key.Text)) return;
            await Store.SaveApiKeyAsync(_key.Text.Trim());
            _key.Text = "";
            await DisplayAlertAsync("OK", "Klucz zapisany.", "OK");
        };

        var reset = new Button { Text = "Zapomnij decyzje o nadawcach" };
        reset.Clicked += async (_, _) =>
        {
            if (await DisplayAlertAsync("Na pewno?", "Usunąć wszystkie reguły?", "Tak", "Nie")) Store.ClearRules();
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children = { _accounts, _email, _password, add, remove, _key, saveKey, reset }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ShowAccountsAsync();
    }

    async Task ShowAccountsAsync()
    {
        var all = await Store.AccountsAsync();
        _accounts.Text = all.Count == 0 ? "Brak kont" : "Konta:\n" + string.Join("\n", all.Keys);
    }
}
