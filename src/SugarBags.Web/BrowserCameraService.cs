using Microsoft.JSInterop;
using SugarBags.UI.Camera;

namespace SugarBags.Web;

/// <summary>
/// Camera and file picking in the browser: a file input that asks for the rear camera
/// (<c>capture="environment"</c>) or for any image (architecture §4.1). The script
/// <c>js/camera.js</c> is loaded with the page, because browsers open a picker only straight
/// after the user's tap, with no download in between.
/// </summary>
public sealed class BrowserCameraService(IJSRuntime js) : ICameraService
{
    public Task<CapturedPhoto?> TakePhotoAsync() => PickAsync(camera: true);

    public Task<CapturedPhoto?> ChoosePhotoAsync() => PickAsync(camera: false);

    private async Task<CapturedPhoto?> PickAsync(bool camera)
    {
        var picked = await js.InvokeAsync<PickedFile?>("sugarBagsCamera.pickPhoto", camera);
        return picked is null ? null : new CapturedPhoto(picked.Bytes, picked.Type, picked.Name);
    }

    private sealed record PickedFile(string Name, string Type, byte[] Bytes);
}
