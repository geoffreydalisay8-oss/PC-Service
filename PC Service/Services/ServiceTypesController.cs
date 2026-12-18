using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class DeviceTypeRecord
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public static class DeviceTypeStore
    {
        private static readonly List<DeviceTypeRecord> _items = new List<DeviceTypeRecord>();
        private static int _nextId = 1;
        private static bool _loaded;

        private static string FilePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCServicesSystem");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "device-types.tsv");
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        var p = line.Split('\t');
                        int id; bool active;
                        if (p.Length >= 4 && int.TryParse(p[0], out id) && bool.TryParse(p[3], out active))
                        {
                            _items.Add(new DeviceTypeRecord { Id = id, Name = p[1], Description = p[2], IsActive = active });
                            if (id >= _nextId) _nextId = id + 1;
                        }
                    }
                    if (_items.Count > 0) return;
                }
            }
            catch { }

            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Laptop", Description = "Notebooks, ultrabooks, and gaming laptops", IsActive = true });
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Desktop", Description = "Tower PCs, workstations, and gaming rigs", IsActive = true });
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Tablet", Description = "Tablets and 2-in-1 touch devices", IsActive = true });
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Printer", Description = "Inkjet, laser, and multifunction printers", IsActive = true });
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Monitor", Description = "LCD, LED, and gaming displays", IsActive = true });
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = "Other", Description = "Other computer hardware and peripherals", IsActive = true });
            Save();
        }

        private static void Save()
        {
            try
            {
                File.WriteAllLines(FilePath, _items.Select(x => string.Join("\t",
                    x.Id,
                    (x.Name ?? "").Replace("\t", " "),
                    (x.Description ?? "").Replace("\t", " "),
                    x.IsActive)));
            }
            catch { }
        }

        public static List<DeviceTypeRecord> GetAll()
        {
            EnsureLoaded();
            return _items.ToList();
        }

        public static List<string> GetActiveNames()
        {
            EnsureLoaded();
            return _items.Where(x => x.IsActive && !string.IsNullOrWhiteSpace(x.Name)).Select(x => x.Name).ToList();
        }

        public static void Add(string name, string description)
        {
            EnsureLoaded();
            var clean = (name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(clean)) throw new InvalidOperationException("Device type name is required.");
            if (_items.Any(x => string.Equals(x.Name, clean, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Device type '" + clean + "' already exists.");
            _items.Add(new DeviceTypeRecord { Id = _nextId++, Name = clean, Description = (description ?? "").Trim(), IsActive = true });
            Save();
        }

        public static void Update(int id, string name, string description)
        {
            EnsureLoaded();
            var clean = (name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(clean)) throw new InvalidOperationException("Device type name is required.");
            if (_items.Any(x => x.Id != id && string.Equals(x.Name, clean, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Another device type named '" + clean + "' already exists.");
            var item = _items.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            item.Name = clean;
            item.Description = (description ?? "").Trim();
            Save();
        }

        public static void ToggleActive(int id)
        {
            EnsureLoaded();
            var item = _items.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            item.IsActive = !item.IsActive;
            Save();
        }
    }

    public sealed class ServiceTypeMeta
    {
        public int EstimatedMinutes { get; set; } = 60;
        public bool IsRecurring { get; set; }
        public string DeviceType { get; set; } = "All Devices";
    }

    public static class ServiceTypeMetaStore
    {
        private static readonly Dictionary<int, ServiceTypeMeta> _cache = new Dictionary<int, ServiceTypeMeta>();
        private static bool _loaded;

        private static string FilePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCServicesSystem");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "service-type-meta.cfg");
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('|');
                    int id, mins; bool rec;
                    if (parts.Length >= 3 && int.TryParse(parts[0], out id) && int.TryParse(parts[1], out mins) && bool.TryParse(parts[2], out rec))
                    {
                        string devType = parts.Length >= 4 && !string.IsNullOrWhiteSpace(parts[3]) ? parts[3].Trim() : "All Devices";
                        _cache[id] = new ServiceTypeMeta { EstimatedMinutes = mins, IsRecurring = rec, DeviceType = devType };
                    }
                }
            }
            catch { }
        }

        public static ServiceTypeMeta Get(int serviceTypeId)
        {
            EnsureLoaded();
            ServiceTypeMeta meta;
            return _cache.TryGetValue(serviceTypeId, out meta) ? meta : new ServiceTypeMeta();
        }

        public static void Set(int serviceTypeId, int estimatedMinutes, bool isRecurring, string deviceType = null)
        {
            EnsureLoaded();
            var existing = Get(serviceTypeId);
            string resolvedType = !string.IsNullOrWhiteSpace(deviceType)
                ? deviceType.Trim().Replace("|", "")
                : (string.IsNullOrWhiteSpace(existing.DeviceType) ? "All Devices" : existing.DeviceType);
            _cache[serviceTypeId] = new ServiceTypeMeta
            {
                EstimatedMinutes = Math.Max(15, estimatedMinutes),
                IsRecurring = isRecurring,
                DeviceType = resolvedType
            };
            try
            {
                File.WriteAllLines(FilePath, _cache.Select(kv =>
                    kv.Key + "|" + kv.Value.EstimatedMinutes + "|" + kv.Value.IsRecurring + "|" + (kv.Value.DeviceType ?? "All Devices")));
            }
            catch { }
        }

        public static List<string> GetAllDeviceTypes()
        {
            EnsureLoaded();
            var list = DeviceTypeStore.GetActiveNames();
            if (list.Count == 0) list = new List<string> { "Laptop", "Desktop", "Tablet", "Other" };
            foreach (var dt in _cache.Values.Select(x => x.DeviceType).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                if (!string.Equals(dt, "All Devices", StringComparison.OrdinalIgnoreCase) &&
                    !list.Any(existing => string.Equals(existing, dt, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(dt);
                }
            }
            return list;
        }
    }

    public sealed class ServiceTypesController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<ServiceTypeItem> Items { get; private set; } = new List<ServiceTypeItem>();

        public async Task<List<ServiceTypeItem>> LoadAsync()
        {
            Items = await _client.GetAsync<List<ServiceTypeItem>>(_client.CompanyPath + "service-types")
                ?? new List<ServiceTypeItem>();
            return Items;
        }

        public List<ServiceTypeItem> Filter(string query, string status)
        {
            IEnumerable<ServiceTypeItem> q = Items;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => x.IsActive);
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => !x.IsActive);
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.ServiceName) && x.ServiceName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Description) && x.Description.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task CreateAsync(ServiceTypeItem data) { return _client.PostAsync(_client.CompanyPath + "service-types", data); }
        public Task UpdateAsync(int id, ServiceTypeItem data) { return _client.PutAsync(_client.CompanyPath + "service-types/" + id, data); }
        public void Dispose() { _client.Dispose(); }
    }
}
