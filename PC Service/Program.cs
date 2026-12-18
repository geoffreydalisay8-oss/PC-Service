
using System;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace PCServicesSystem
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            var phCulture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
            phCulture.NumberFormat.CurrencySymbol = "\u20B1";
            CultureInfo.DefaultThreadCurrentCulture = phCulture;
            CultureInfo.DefaultThreadCurrentUICulture = phCulture;
            Thread.CurrentThread.CurrentCulture = phCulture;
            Thread.CurrentThread.CurrentUICulture = phCulture;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            UiTheme.Install(); // themes dialogs automatically
            Views.Shell.MainShell.ScreenFactory = Controllers.ScreenFactoryRegistry.Create;

            Process apiProcess = null;
            try
            {
                apiProcess = StartApiIfNeeded();
                Application.Run(new LoginForm());     
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    "PC Service could not start.\r\n\r\n" + error.Message,
                    "PC Service", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                StopApi(apiProcess);
            }
        }

        private static Process StartApiIfNeeded()
        {
            Uri apiUri;
            if (!Uri.TryCreate(ConfigurationManager.AppSettings["ApiBaseUrl"], UriKind.Absolute, out apiUri))
                throw new InvalidOperationException("Set a valid ApiBaseUrl in PC Service.exe.config.");

            if (!string.Equals(apiUri.Host, "localhost", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(apiUri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(apiUri.Host, "::1", StringComparison.OrdinalIgnoreCase))
                return null;

            // If PcService.API is already running (e.g., launched by Visual Studio Multiple Startup Projects),
            // wait up to 30 seconds for it to finish binding instead of spawning a second competing API instance.
            bool externalApiLaunching = Process.GetProcessesByName("PcService.api").Length > 0;
            var waitBudget = externalApiLaunching ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(3);
            var waitExisting = Stopwatch.StartNew();
            while (waitExisting.Elapsed < waitBudget)
            {
                if (IsApiAvailable(apiUri))
                    return null;
                if (!externalApiLaunching && Process.GetProcessesByName("PcService.api").Length > 0)
                {
                    externalApiLaunching = true;
                    waitBudget = TimeSpan.FromSeconds(30);
                }
                Thread.Sleep(250);
            }
            if (externalApiLaunching)
                return null;

            string configuration = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/')).Name;
            string solutionRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\.."));
            string apiProjectDirectory = Path.Combine(solutionRoot, "PcService.API");

            // Look for an already-built API (current configuration first, then the other one).
            string apiAssemblyPath = null;
            foreach (string config in new[] { configuration, "Debug", "Release" })
            {
                string candidate = Path.Combine(apiProjectDirectory, "bin", config, "net10.0", "PcService.api.dll");
                if (File.Exists(candidate)) { apiAssemblyPath = candidate; break; }
            }

            ProcessStartInfo startInfo;
            if (apiAssemblyPath != null)
            {
                startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "\"" + apiAssemblyPath + "\"",
                    WorkingDirectory = Path.GetDirectoryName(apiAssemblyPath),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
            }
            else
            {
                // Not built yet: let the .NET SDK build and run it (first start takes longer).
                string csproj = Path.Combine(apiProjectDirectory, "PcService.api.csproj");
                if (!File.Exists(csproj))
                    throw new FileNotFoundException(
                        "The PcService.API project was not found next to PC Service.\r\n" +
                        "Expected folder: " + apiProjectDirectory + "\r\n\r\n" +
                        "Keep the whole solution folder together, or start the API yourself " +
                        "and set ApiBaseUrl in PC Service.exe.config.", csproj);

                startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "run --project \"" + csproj + "\" --no-launch-profile",
                    WorkingDirectory = apiProjectDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
            }
            startInfo.EnvironmentVariables["ASPNETCORE_URLS"] = apiUri.AbsoluteUri.TrimEnd('/');

            var process = Process.Start(startInfo);
            if (process == null)
                throw new InvalidOperationException("Could not start the PC Service API process.");

            var timeout = Stopwatch.StartNew();
            while (timeout.Elapsed < TimeSpan.FromSeconds(90))
            {
                if (process.HasExited)
                {
                    int exitCode = process.ExitCode;
                    process.Dispose();
                    // If another API instance (e.g., Visual Studio Multiple Startup) finished binding the port, use it cleanly
                    if (IsApiAvailable(apiUri))
                        return null;
                    throw new InvalidOperationException(
                        "The PC Service API stopped during startup (exit code " + exitCode + ").");
                }

                if (IsApiAvailable(apiUri))
                    return process;

                Thread.Sleep(250);
            }

            StopApi(process);
            throw new TimeoutException("The PC Service API did not become available within 90 seconds. Make sure the .NET 10 SDK is installed and the SQL Server database is reachable.");
        }

        private static bool IsApiAvailable(Uri apiUri)
        {
            var request = (HttpWebRequest)WebRequest.Create(apiUri);
            request.Method = "GET";
            request.Timeout = 500;
            request.ReadWriteTimeout = 500;
            request.Proxy = null;

            try
            {
                using (request.GetResponse())
                {
                    return true;
                }
            }
            catch (WebException error)
            {
                if (error.Response != null)
                {
                    error.Response.Dispose();
                    return true;
                }

                return false;
            }
        }

        private static void StopApi(Process process)
        {
            if (process == null)
                return;

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(5000);
                }
            }
            finally
            {
                process.Dispose();
            }
        }
    }
}
