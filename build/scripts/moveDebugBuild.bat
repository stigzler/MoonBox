@echo off
setlocal ENABLEDELAYEDEXPANSION
REM Put the below in your post-Build event command line in your project properties:
REM Replace {pluginPath} with your path to your (development?) launchbox plugin directory e.g. "C:\LaunchBox\Plugins\MyPlugin"
REM Replace {buildPath} with the relative path from the solution folder to your debug build files e.g. "src\MoonBox.Core\bin\Debug"
REM call "$(SolutionDir)build\scripts\moveDebugBuild.bat" "$(ConfigurationName)" "$(SolutionDir)" "{pluginPath}" "{buildPath}"

set "ConfigurationName=%~1"
set "SolutionDir=%~2"
set "PluginPath=%~3"
set "BuildPath=%~4"

echo  -------------- Starting PLUGIN Post-build Script --------------

:: ------ COPY PLUGIN FOLDER IN DEBUG MODE ------------

if [!ConfigurationName!]==[Debug]  (
	echo Build is [debug], therefore copying build from debug folder to Launchbox plugin path: !PluginPath!
	if not exist "!PluginPath!" (
		echo Creating plugin path: !PluginPath!
		mkdir "!PluginPath!"
	)
	robocopy "!SolutionDir!\!BuildPath!" "!PluginPath!"

	REM LaunchBox already ships the framework assemblies in its own Core folder. A stale (or newer) copy left in the
	REM plugin folder makes the plugin scan fail with 0x80131040 "manifest definition does not match the assembly
	REM reference", and robocopy never deletes, so purge them after every copy.
	REM ("REM" not "::" here - a "::" label inside a parenthesised block is parsed as a drive letter.)
	for %%F in ("!PluginPath!\System.*.dll") do (
		if exist "%%~F" (
			echo   Removing framework assembly that LaunchBox supplies itself: %%~nxF
			del /q "%%~F"
		)
	)
)

exit /b 0