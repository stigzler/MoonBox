using MoonBox.Core.Models;
using stigzler.ScreenscraperWrapper.DTOs;
using stigzler.ScreenscraperWrapper.Results;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Capabilities.Connections;
using Unbroken.LaunchBox.Plugins.Data;

namespace MoonBox.Core.Services
{
    public class LaunchboxService
    {
        private ScreenscraperService _screenscraperService = new ScreenscraperService("stigzler", "astraastra");

        public async Task EnsurePlatform(string platformName,  string platformDescription)
        {

            IPlatform? platform = PluginHelper.DataManager.GetAllPlatforms().Where(p => p.Name == platformName).FirstOrDefault();
            if (platform == null)
            {
                platform = CreateNewPlatform(platformName, platformDescription);
            }
            platform.Notes = platformDescription;

            //IEmulator? emulator = PluginHelper.DataManager.GetAllEmulators().Where(e => e.Title == emulatorName).FirstOrDefault();
            //if (emulator == null)
            //{
            //    emulator = CreateNewEmulator(emulatorName, platformName, moonlightPath, sunshineClientName);
            //}
            //emulator.Title = emulatorName;
            //emulator.FileNameWithoutExtensionAndPath = true;
            //emulator.ApplicationPath = moonlightPath;
            //emulator.CommandLine = $"stream \"{sunshineClientName}\"";

            PluginHelper.DataManager.Save();
        }

        private IPlatform CreateNewPlatform(string platformName, string platformDescription)
        {
            IPlatform platform = PluginHelper.DataManager.AddNewPlatform(platformName);
            PluginHelper.DataManager.Save();
            return platform;
        }

        private IEmulator CreateNewEmulator(string emulatorName, string platformName, string moonlightPath, string sunshineClientName)
        {
            IEmulator emulator = PluginHelper.DataManager.AddNewEmulator();

            IEmulatorPlatform emulatorPlatform = emulator.AddNewEmulatorPlatform();

            emulatorPlatform.Platform = platformName;
            emulatorPlatform.IsDefault = true;

            PluginHelper.DataManager.Save();
            return emulator;

        }

        /// <summary>
        /// Bloody hell - knew I should have don DI! Nemmind - yer a long time dead
        /// </summary>
        /// <returns></returns>
        public async Task UpdateScreenscraperCredentials(string username, string password)
        {
            _screenscraperService.UpdateCredentials(username,password);
        }

        /// <summary>
        /// Aware I really should be doing DI, but small app
        /// </summary>
        /// <param name="sunshineService"></param>
        /// <returns></returns>
        public async Task<string> UpdateMoonlightApplications(JsonArray applications, string platformName, string moonlightExe, string sunshineClientName,
                                                                bool downloadBoxart = true)
        {
            int userThreads = await _screenscraperService.GetUserThreads();
            Debug.WriteLine($"User Threads: {userThreads}");

            IPlatform platform = PluginHelper.DataManager.GetPlatformByName(platformName);

            if (platform == null) return $"Platform could not be found: {platformName}";

            List<IPlatformFolder> platformFolders = platform.GetAllPlatformFolders().ToList();

            //string romsPath = ResolvedGamesPath(platform.Folder, platformName);

            List<ApiGameSearchParameters> apiGameSearchParameters = new List<ApiGameSearchParameters>();

            foreach (JsonNode? app in applications)
            {
                IGame game = platform.GetAllGames(true, true).FirstOrDefault(g => g.Title == app["name"].ToString());

                if (game == null)
                {
                    game = PluginHelper.DataManager.AddNewGame(app["name"].ToString());
                    game.Platform = platformName;
                }

                game.ApplicationPath = moonlightExe;
                game.CommandLine = $"stream \"{sunshineClientName}\" \"{app["name"].ToString()}\"";

                apiGameSearchParameters.Add(new ApiGameSearchParameters() {  GameName = game.Title });
            }

            // Now do screenscraper ops
            List<ApiGetDataOutcome> getDataOutcomes = await _screenscraperService.GetGameSearchOutcomes(apiGameSearchParameters);



            PluginHelper.DataManager.Save();

            return string.Empty;
        }

        /// <summary>
        /// Gets the LaunchBox data root - the folder that contains Games, Images, Data and Plugins.
        /// </summary>
        private static string LaunchBoxRoot()
        {
            // LaunchBox's own binaries live in a "Core" subfolder, so the app base directory points there
            // rather than at the data root.
            string baseDirectory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            DirectoryInfo directory = new(baseDirectory);

            return directory.Name.Equals("Core", StringComparison.OrdinalIgnoreCase)
                ? directory.Parent?.FullName ?? baseDirectory
                : baseDirectory;
        }

        /// <summary>
        /// Resolves the platform's configured game folder into an absolute path.
        /// </summary>
        /// <param name="platformFolder">The platform's raw <see cref="IPlatform.Folder"/> value; may be null or relative.</param>
        /// <param name="platformName">Used to build the default folder when none is configured.</param>
        private static string ResolvedGamesPath(string? platformFolder, string platformName)
        {
            // LaunchBox resolves relative platform folders against its own install directory.
            string launchBoxRoot = LaunchBoxRoot();

            // Not configured -> default to {LaunchBox}\Games\{PlatformName}
            if (string.IsNullOrWhiteSpace(platformFolder))
            {
                return Path.GetFullPath(Path.Combine(launchBoxRoot, "Games", platformName));
            }

            // "C:\Games\Moonlight" or "\\HPServer\Games\Moonlight" -> already absolute, use as-is
            if (Path.IsPathRooted(platformFolder))
            {
                return Path.GetFullPath(platformFolder.Trim());
            }

            // "Games\Moonlight" (or any other relative path) -> relative to the LaunchBox root
            return Path.GetFullPath(Path.Combine(launchBoxRoot, platformFolder.Trim()));
        }

    }
}
