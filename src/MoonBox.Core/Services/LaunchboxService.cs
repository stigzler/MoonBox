using MoonBox.Core.Models;
using stigzler.ScreenscraperWrapper.DTOs;
using stigzler.ScreenscraperWrapper.Results;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Capabilities.Connections;
using Unbroken.LaunchBox.Plugins.Data;

namespace MoonBox.Core.Services
{
    public class LaunchboxService
    {
        private ScreenscraperService _screenscraperService = new ScreenscraperService("davesnothereman", "37dicj8s7ej");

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
            await _screenscraperService.UpdateCredentials(username,password);
        }

        /// <summary>
        /// Aware I really should be doing DI, but small app
        /// </summary>
        /// <param name="applications">The <c>apps</c> array from Sunshine, in its original order.</param>
        /// <param name="sunshineService">Used to download app covers; must already be configured.</param>
        /// <param name="sunshineServerName">The name Moonlight knows the Sunshine server by; passed to <c>moonlight stream</c>.</param>
        /// <param name="progress">Optional receiver for status text and a completed/total count, reported once per application.</param>
        /// <returns>An error message, or an empty string on success.</returns>
        public async Task<string> UpdateMoonlightApplications(JsonArray applications, SunshineService sunshineService, string platformName,
                                                              string moonlightExe, string sunshineServerName,
                                                              IProgress<SyncProgress>? progress = null, bool downloadBoxart = true)
        {
            IPlatform? platform = PluginHelper.DataManager.GetPlatformByName(platformName);

            if (platform == null)
            {
                return $"Could not find Platform in Launchbox: {platformName}";
            }

            string boxartPath = string.Empty;

            if (downloadBoxart && platform != null)
            {
                IPlatformFolder? frontBoxartFolder = platform.GetAllPlatformFolders()
                    .FirstOrDefault(pf => pf.MediaType == ImageTypes.BoxFront);

                if (frontBoxartFolder == null)
                {
                    return $"No \"{ImageTypes.BoxFront}\" image folder is configured for platform: {platformName}";
                }

                if (string.IsNullOrWhiteSpace(frontBoxartFolder.FolderPath))
                {
                    return $"The \"{ImageTypes.BoxFront}\" image folder has no path set for platform: {platformName}";
                }

                boxartPath = ResolveLaunchBoxPath(frontBoxartFolder.FolderPath);
                Directory.CreateDirectory(boxartPath);
            }

            List<IGame> existingGames = platform.GetAllGames(true, true).ToList();
            List<string> failedCovers = new();
            int total = applications.Count;

            progress?.Report(new SyncProgress("Preparing LaunchBox games...", 0, total));

            for (int i = 0; i < applications.Count; i++)
            {
                string? appName = applications[i]?["name"]?.GetValue<string>();

                if (string.IsNullOrWhiteSpace(appName))
                {
                    continue;
                }

                progress?.Report(new SyncProgress($"Updating game in LaunchBox: {appName}", i, total));

                IGame? game = existingGames.FirstOrDefault(g => g.Title == appName);

                if (game == null)
                {
                    game = PluginHelper.DataManager.AddNewGame(appName);
                    game.Platform = platformName;
                    existingGames.Add(game);
                }

                game.ApplicationPath = moonlightExe;
                game.CommandLine = $"stream \"{sunshineServerName}\" \"{appName}\"";

                if (!downloadBoxart)
                {
                    continue;
                }

                string coverPath = Path.Combine(boxartPath, $"{SanitizeFileName(appName)}-01.png");

                progress?.Report(new SyncProgress($"Downloading artwork for: {appName}", i, total));

                try
                {
                    // Covers are indexed by the app's position in apps.json, zero-based.
                    byte[] cover = await sunshineService.GetApplicationCoverAsync(i);

                    if (cover.Length == 0)
                    {
                        continue;
                    }

                    await File.WriteAllBytesAsync(coverPath, cover);
                }
                catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    // The app exists in Sunshine but has no cover uploaded.
                }
                catch (HttpRequestException ex)
                {
                    // Keep going so the remaining games and covers still get processed and saved.
                    failedCovers.Add($"{appName} ({ex.Message})");
                }
            }

            progress?.Report(new SyncProgress("Saving LaunchBox data...", total, total));

            PluginHelper.DataManager.Save();

            return failedCovers.Count == 0
                ? string.Empty
                : $"Games updated, but covers could not be downloaded for {failedCovers.Count} app(s): {string.Join("; ", failedCovers)}";
        }

        /// <summary>
        /// Applies LaunchBox's own filename rule: every character that is illegal in a Windows filename, plus the
        /// apostrophe, is collapsed into a single underscore. Reproducing it exactly keeps the downloaded art in
        /// the file name LaunchBox looks for.
        /// </summary>
        private static string SanitizeFileName(string filenameOrTitle)
        {
            return string.IsNullOrEmpty(filenameOrTitle)
                ? filenameOrTitle
                : Regex.Replace(filenameOrTitle, @"[\\/:*?""<>|']+", "_");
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
        /// Resolves a folder path stored by LaunchBox into an absolute path.
        /// </summary>
        /// <param name="folderPath">A folder as LaunchBox stores it: either absolute, or relative to the LaunchBox root.</param>
        private static string ResolveLaunchBoxPath(string folderPath)
        {
            // "C:\Games\Moonlight" or "\\HPServer\Games\Moonlight" -> already absolute, use as-is
            if (Path.IsPathRooted(folderPath))
            {
                return Path.GetFullPath(folderPath.Trim());
            }

            // "Games\Moonlight" (or any other relative path) -> relative to the LaunchBox root
            return Path.GetFullPath(Path.Combine(LaunchBoxRoot(), folderPath.Trim()));
        }

        /// <summary>
        /// Resolves the platform's configured game folder into an absolute path.
        /// </summary>
        /// <param name="platformFolder">The platform's raw <see cref="IPlatform.Folder"/> value; may be null or relative.</param>
        /// <param name="platformName">Used to build the default folder when none is configured.</param>
        private static string ResolvedGamesPath(string? platformFolder, string platformName)
        {
            // Not configured -> default to {LaunchBox}\Games\{PlatformName}
            if (string.IsNullOrWhiteSpace(platformFolder))
            {
                return Path.GetFullPath(Path.Combine(LaunchBoxRoot(), "Games", platformName));
            }

            return ResolveLaunchBoxPath(platformFolder);
        }

    }
}
