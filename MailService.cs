using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;
using MimeKit;

namespace MailCleaner;

public record MailRef(string Account, UniqueId Id, uint Validity);

public class SenderGroup
{
    public required string Address { get; init; }
    public string Name { get; set; } = "";
    public List<MailRef> Mails { get; } = new();
    public List<string> Subjects { get; } = new();
    public string? UnsubscribeUrl { get; set; }
    public bool OneClick { get; set; }
    public string? AiAction { get; set; }
    public string? AiReason { get; set; }

    public string Title => $"{Mails.Count} × {(Name == "" ? Address : Name)}";
    public string Details => $"{Address}\n{string.Join(" | ", Subjects.Take(2))}" +
        (AiAction is null ? "" : $"\nAI: {AiAction} – {AiReason}");
}

public static class MailService
{
    const int MaxPerAccount = 2000;

    public static async Task<ImapClient> ConnectAsync(string email, string password)
    {
        var client = new ImapClient();
        client.CheckCertificateRevocation = false;
         try
        {
            await client.ConnectAsync("imap.gmail.com", 993, SecureSocketOptions.SslOnConnect);
            await client.AuthenticateAsync(email, password);
            return client;
        }
        catch { client.Dispose(); throw; }
    }

    public static async Task<List<SenderGroup>> ScanAsync(Dictionary<string, string> accounts)
    {
        var groups = new Dictionary<string, SenderGroup>();
        foreach (var (email, password) in accounts)
        {
            using var client = await ConnectAsync(email, password);
            var inbox = client.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadOnly);
            if (inbox.Count == 0) continue;

            var request = new FetchRequest(
                MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags,
                new[] { HeaderId.ListUnsubscribe, HeaderId.ListUnsubscribePost });

            var items = await inbox.FetchAsync(Math.Max(0, inbox.Count - MaxPerAccount), -1, request);

            foreach (var item in items.Reverse())
            {
                // Maile oznaczone gwiazdką są nietykalne.
                if (item.Flags?.HasFlag(MessageFlags.Flagged) == true) continue;

                var from = item.Envelope?.From.Mailboxes.FirstOrDefault();
                if (from is null) continue;

                var address = from.Address.ToLowerInvariant();
                if (!groups.TryGetValue(address, out var group))
                    groups[address] = group = new SenderGroup { Address = address, Name = from.Name ?? "" };

                group.Mails.Add(new MailRef(email, item.UniqueId, inbox.UidValidity));
                if (group.Subjects.Count < 5) group.Subjects.Add(item.Envelope!.Subject ?? "(bez tematu)");

                if (group.UnsubscribeUrl is null)
                {
                    var header = item.Headers?[HeaderId.ListUnsubscribe];
                    var url = header?.Split(',')
                        .Select(p => p.Trim().Trim('<', '>'))
                        .FirstOrDefault(p => p.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
                    if (url is not null)
                    {
                        group.UnsubscribeUrl = url;
                        group.OneClick = item.Headers?[HeaderId.ListUnsubscribePost] is not null;
                    }
                }
            }
            await client.DisconnectAsync(true);
        }
        return groups.Values.OrderByDescending(g => g.Mails.Count).ToList();
    }

    // Przenosi do kosza (nie kasuje trwale).
    public static async Task<int> TrashAsync(IEnumerable<MailRef> mails, Dictionary<string, string> accounts)
    {
        var moved = 0;
        foreach (var account in mails.GroupBy(m => m.Account))
        {
            using var client = await ConnectAsync(account.Key, accounts[account.Key]);
            var trash = client.GetFolder(SpecialFolder.Trash)
                ?? throw new InvalidOperationException("Nie znaleziono kosza. W Gmailu włącz widoczność kosza w IMAP.");
            var inbox = client.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadWrite);
            var ids = account.Where(m => m.Validity == inbox.UidValidity).Select(m => m.Id).ToList();
            foreach (var chunk in ids.Chunk(200))
            {
                await inbox.MoveToAsync(chunk, trash);
                moved += chunk.Length;
            }
            await client.DisconnectAsync(true);
        }
        return moved;
    }

    public static async Task UnsubscribeAsync(SenderGroup group)
    {
        if (group.UnsubscribeUrl is null) return;
        if (!group.OneClick)
        {
            await Browser.Default.OpenAsync(group.UnsubscribeUrl, BrowserLaunchMode.SystemPreferred);
            return;
        }
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var body = new FormUrlEncodedContent(new Dictionary<string, string> { ["List-Unsubscribe"] = "One-Click" });
        (await http.PostAsync(group.UnsubscribeUrl, body)).EnsureSuccessStatusCode();
    }
}
