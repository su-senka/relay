namespace Relay.Core.Contracts.Imaging.Exceptions;

public sealed class ImageTooSmallException(int minEdgePixels)
    : InvalidImageException($"Image is too small — it must be at least {minEdgePixels}×{minEdgePixels} pixels.");
