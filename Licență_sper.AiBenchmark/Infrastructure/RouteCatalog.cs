using System.Text.Json;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Catalog static al rutelor jocului — încărcat o singură dată din
    /// <c>wwwroot/images/routes.json</c> și partajat între strategiile de benchmark.
    /// Replică logica din <see cref="Licență_sper.Services.AiPlayerService"/>
    /// dar într-o formă reutilizabilă (Random, Greedy etc. au nevoie de același graf).
    /// </summary>
    public class RouteCatalog
    {
        public record RouteEdge(
            string Id,
            string FromCity,
            string ToCity,
            string Color,
            int Segments);

        public IReadOnlyList<RouteEdge> Edges { get; }
        public IReadOnlyDictionary<string, IReadOnlyList<RouteEdge>> Adjacency { get; }

        public RouteCatalog(string webRootPath)
        {
            var path = Path.Combine(webRootPath, "images", "routes.json");
            if (!File.Exists(path))
                throw new FileNotFoundException("routes.json lipsește.", path);

            var edges = new List<RouteEdge>();
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);

            JsonElement arr;
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                arr = doc.RootElement;
            else if (doc.RootElement.TryGetProperty("routes", out var routesProp)
                && routesProp.ValueKind == JsonValueKind.Array)
                arr = routesProp;
            else
                throw new InvalidDataException("routes.json are structură neașteptată.");

            foreach (var item in arr.EnumerateArray())
            {
                if (!item.TryGetProperty("id", out var idEl)) continue;
                var id = idEl.GetString() ?? "";
                if (id.Length == 0) continue;

                var color = item.TryGetProperty("color", out var colorEl)
                    ? (colorEl.GetString() ?? "gray")
                    : "gray";
                int segCount = 0;
                if (item.TryGetProperty("segments", out var segsEl)
                    && segsEl.ValueKind == JsonValueKind.Array)
                    segCount = segsEl.GetArrayLength();
                if (segCount <= 0) continue;

                var parts = id.Split('-');
                if (parts.Length < 2) continue;
                var fromCity = parts[0].Trim().ToLowerInvariant();
                var toCity = parts[1].Trim().ToLowerInvariant();
                if (fromCity.Length == 0 || toCity.Length == 0) continue;

                edges.Add(new RouteEdge(id, fromCity, toCity, color.ToLowerInvariant(), segCount));
            }

            Edges = edges;

            var adj = new Dictionary<string, List<RouteEdge>>();
            foreach (var e in edges)
            {
                if (!adj.TryGetValue(e.FromCity, out var la)) adj[e.FromCity] = la = new();
                la.Add(e);
                if (!adj.TryGetValue(e.ToCity, out var lb)) adj[e.ToCity] = lb = new();
                lb.Add(e);
            }
            Adjacency = adj.ToDictionary(
                kv => kv.Key,
                kv => (IReadOnlyList<RouteEdge>)kv.Value);
        }
    }
}
