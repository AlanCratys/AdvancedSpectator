# Build from source

Use .NET SDK 8, Lethal Company V81 and BepInEx 5.4. Game and loader libraries are local build prerequisites and are not included. Run commands from the directory containing this file.

Run dotnet build . -c Release -p:GameDir="D:\Steam\steamapps\common\Lethal Company" -p:BepInExDir="C:\path\to\BepInEx". Adjust both paths for your local installation.

For a Thunderstore archive, install Python 3.11+ and tcli 0.2.4. Set GameDir and BepInExDir as environment variables when overriding defaults. Run python package.py from the repository or the supplied Source directory. The script stages files in artifacts/source and validates dist/. It does not publish. To regenerate the supplied icon on Windows, run thunderstore/icon.ps1 with the package name as its argument.

The original code by ALAN_TEAM and the icon generator are released under GPL-3.0-only, without warranty. Keep LICENSE and NOTICE.md with the corresponding source. See README.md for installation.

## README images

The GitHub README pairs views side by side. Packaging converts these pairs to individual Markdown images in the Thunderstore README. GIFs are served from the repository's matching release tag, not installed with the DLL. Before publishing, verify all 22 raw image URLs anonymously against the approved public revision. A private branch or unpublished image will not render for players. Check the package README in Thunderstore's Markdown preview as well.

## Indoor reveal

The game supplies Unity.RenderPipelines.Core.Runtime and Unity.RenderPipelines.HighDefinition.Runtime. Both references are build-only and must stay out of the package. No Unity Editor build or external shader bundle is required. ForegroundVeil crops a second HDRP frustum around the watched subject, then uses UI mesh alpha for the reveal and two bilinear downsampling steps for the soft edge.

Design references: [HDRP Custom Passes](https://github.com/alelievr/HDRP-Custom-Passes) for separate visibility and blur passes and [Lethal Company asset bundling](https://lethal.wiki/dev/intermediate/asset-bundling) for evaluating shader packaging. No shader or asset from these examples is included.

Test with IndoorCutaway enabled. Compare a wall crossing with LocalReveal on and off, then toggle ForegroundBlur. Check that the original camera near plane stays unchanged during local reveal. Leave spectating and check that the inset camera stops rendering.
