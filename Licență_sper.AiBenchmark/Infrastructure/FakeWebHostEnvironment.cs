using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace Licență_sper.AiBenchmark.Infrastructure
{
    /// <summary>
    /// Implementare minimală de <see cref="IWebHostEnvironment"/> pentru benchmark.
    /// <see cref="AiPlayerService"/> are nevoie doar de <c>WebRootPath</c> (citirea
    /// <c>wwwroot/images/routes.json</c>). Restul câmpurilor sunt stub-uri.
    /// </summary>
    public class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Benchmark";
        public string ApplicationName { get; set; } = "Licență_sper.AiBenchmark";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        /// <summary>
        /// Caută folderul <c>wwwroot</c> al proiectului <c>Licență_sper</c> pornind
        /// din directorul curent / cel de execuție și urcând în arbore până-l
        /// găsește.  Aruncă <see cref="DirectoryNotFoundException"/> dacă nu
        /// există <c>wwwroot/images/routes.json</c>.
        /// </summary>
        public static FakeWebHostEnvironment FindForMainProject()
        {
            string[] startPoints = new[]
            {
                AppContext.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            foreach (var start in startPoints)
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    // Caz 1: suntem fix lângă folderul Licență_sper.
                    var candidate1 = Path.Combine(dir.FullName, "Licență_sper", "wwwroot");
                    if (File.Exists(Path.Combine(candidate1, "images", "routes.json")))
                        return new FakeWebHostEnvironment
                        {
                            WebRootPath = candidate1,
                            ContentRootPath = Path.Combine(dir.FullName, "Licență_sper")
                        };

                    // Caz 2: directorul curent are deja un wwwroot.
                    var candidate2 = Path.Combine(dir.FullName, "wwwroot");
                    if (File.Exists(Path.Combine(candidate2, "images", "routes.json")))
                        return new FakeWebHostEnvironment
                        {
                            WebRootPath = candidate2,
                            ContentRootPath = dir.FullName
                        };

                    dir = dir.Parent;
                }
            }

            throw new DirectoryNotFoundException(
                "Nu am găsit wwwroot/images/routes.json. Rulează benchmark-ul din " +
                "rădăcina soluției (sau dintr-un subfolder al ei).");
        }
    }
}
