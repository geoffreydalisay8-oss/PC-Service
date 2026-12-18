using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class TermsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<TermsItem> Items { get; private set; } = new List<TermsItem>();

        public async Task<List<TermsItem>> LoadAsync()
        {
            Items = await _client.GetAsync<List<TermsItem>>("api/terms-and-conditions")
                ?? new List<TermsItem>();
            return Items;
        }

        public List<TermsItem> Filter(string query, string status)
        {
            IEnumerable<TermsItem> q = Items;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => x.IsActive);
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => !x.IsActive);
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.Title) && x.Title.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Content) && x.Content.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task CreateAsync(TermsItem data) { return _client.PostAsync("api/terms-and-conditions", data); }
        public void Dispose() { _client.Dispose(); }
    }

    public static class TermsAcceptanceStore
    {
        private static string FilePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCServicesSystem");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "terms-accepted.cfg");
            }
        }

        public static int GetAcceptedVersion(int userId)
        {
            try
            {
                if (!File.Exists(FilePath)) return 0;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('=');
                    int u, v;
                    if (parts.Length == 2 && int.TryParse(parts[0], out u) && u == userId && int.TryParse(parts[1], out v))
                        return v;
                }
            }
            catch { }
            return 0;
        }

        public static void MarkAccepted(int userId, int version)
        {
            try
            {
                var map = new Dictionary<int, int>();
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        var parts = line.Split('=');
                        int u, v;
                        if (parts.Length == 2 && int.TryParse(parts[0], out u) && int.TryParse(parts[1], out v))
                            map[u] = v;
                    }
                }
                map[userId] = version;
                File.WriteAllLines(FilePath, map.Select(kv => kv.Key + "=" + kv.Value));
            }
            catch { }
        }
    }
}
