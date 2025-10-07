# AssetOptimizer

![Sprite Duplicate Finder](Docs/SpriteDuplicateFinder.png)

The **AssetOptimizer** assembly provides a comprehensive suite of editor utilities and tools for optimizing, managing, and maintaining assets within Unity projects. It is designed to streamline asset workflows, reduce project bloat, and help developers keep their asset folders organized and efficient.

## Features

- **Asset Management Utilities:**  
  Move, rename, and organize assets with advanced logic (e.g., move to unused, trash, or custom folders).
- **Duplicate & Visually Similar Image Finder:**  
  Detect and manage duplicate sprites and other assets, as well as find visually similar images to help consolidate redundant content.
- **Automatic Sprite Usage Replacement:**  
  Automatically search for all usages of a sprite across the project and replace them with another sprite. This is especially useful when migrating to sprite atlases—quickly update references from old individual images to packed atlas sprites.
- **Integration with amazing AssetUsageDetector:**  
  Find references and usages of assets across the project.

## Usage

 * **Sprite Duplicate Finder**: Use Unity Editor menu `Tools/Asset Optimizer/Find Duplicate && Similar Images` to find and manage duplicate and visually similar images.
 * **Auto-patch all images with 9-patch**: Use Unity Editor menu `Tools/Asset Optimizer/Optimize ALL Asset Images to 9-Patch` to automatically convert all PNG images in the project to 9-patch format.

To use programmatically, reference the main service classes in `Editor/Services/` and related utility methods.

## Requirements

- Some features require the [AssetUsageDetector](https://github.com/yasirkula/UnityAssetUsageDetector) package.

## Contributing

Contributions and suggestions are welcome! Please follow the project's code style and DDD guidelines.
