namespace Valve.VR;

public enum EVRSubmitFlags
{
	Submit_Default = 0,
	Submit_LensDistortionAlreadyApplied = 1,
	Submit_GlRenderBuffer = 2,
	Submit_Reserved = 4,
	Submit_TextureWithPose = 8,
	Submit_TextureWithDepth = 0x10,
	Submit_FrameDiscontinuity = 0x20,
	Submit_VulkanTextureWithArrayData = 0x40,
	Submit_GlArrayTexture = 0x80,
	Submit_IsEgl = 0x100,
	Submit_Reserved2 = 0x8000,
	Submit_Reserved3 = 0x10000,
	Submit_Reserved4 = 0x20000,
	Submit_Reserved5 = 0x40000
}
