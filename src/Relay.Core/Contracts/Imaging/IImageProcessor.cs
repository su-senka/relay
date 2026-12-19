using Relay.Core.Contracts.Imaging.Exceptions;

namespace Relay.Core.Contracts.Imaging;

public interface IImageProcessor
{
    byte[] NormalizeToSquareJpeg(byte[] input, int edgePixels, int quality, int minEdgePixels);
}
