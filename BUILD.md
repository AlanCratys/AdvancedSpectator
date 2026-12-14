# Build from source

Use .NET SDK 8, Lethal Company V81 and BepInEx 5.4. Game and loader libraries are local build prerequisites and are not included. Run commands from the directory containing this file.

Run dotnet build . -c Release -p:GameDir="D:\Steam\steamapps\common\Lethal Company" -p:BepInExDir="C:\path\to\BepInEx". Adjust both paths for your local installation.

For a Thunderstore archive, install Python 3.11+ and tcli 0.2.4. Set GameDir and BepInExDir as environment variables when overriding defaults. Run python package.py from the repository or the supplied Source directory. The script stages files in artifacts/source and validates dist/. It does not publish. To regenerate the supplied icon on Windows, run thunderstore/icon.ps1 with the package name as its argument.

The original code by ALAN_TEAM and the icon generator are released under GPL-3.0-only, without warranty. Keep LICENSE and NOTICE.md with the corresponding source. See README.md for installation.
