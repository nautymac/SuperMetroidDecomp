using Godot;

namespace Engine.Core;

/// <summary>
/// The picture the window shows while the game is shown in stereo 3D: the two eyes' pictures (<see cref="StereoBands"/>)
/// laid out as the look asks (<see cref="StereoLook"/>). It is the size of the game's
/// picture, so a filter draws it as it would the picture.
/// </summary>
public sealed partial class StereoCompose : SubViewport
{
    private const string Code = """
        shader_type canvas_item;
        render_mode blend_disabled, unshaded;

        // Each eye's picture.
        uniform sampler2D left_eye : filter_nearest, repeat_disable;
        uniform sampler2D right_eye : filter_nearest, repeat_disable;
        // 1 side by side, 2 top and bottom, 3 red-cyan.
        uniform int layout = 1;
        // 1 for the eyes as they are, -1 to give each the other's picture.
        uniform float eyes = 1.0;

        vec3 eye(vec2 uv, float side) {
            return side > 0.0 ? texture(left_eye, uv).rgb : texture(right_eye, uv).rgb;
        }

        void fragment() {
            vec2 uv = UV;
            vec3 shown;
            if (layout == 1) {
                bool left = uv.x < 0.5;
                shown = eye(vec2(left ? uv.x * 2.0 : uv.x * 2.0 - 1.0, uv.y), left ? eyes : -eyes);
            } else if (layout == 2) {
                bool top = uv.y < 0.5;
                shown = eye(vec2(uv.x, top ? uv.y * 2.0 : uv.y * 2.0 - 1.0), top ? eyes : -eyes);
            } else {
                // Dubois's least-squares red-cyan matrices: each row gives one colour of the shown picture.
                vec3 l = eye(uv, eyes);
                vec3 r = eye(uv, -eyes);
                shown = clamp(vec3(
                    dot(l, vec3(0.4561, 0.500484, 0.176381)) + dot(r, vec3(-0.0434706, -0.0879388, -0.00155529)),
                    dot(l, vec3(-0.0400822, -0.0378246, -0.0157589)) + dot(r, vec3(0.378476, 0.73364, -0.0184503)),
                    dot(l, vec3(-0.0152161, -0.0205971, -0.00546856)) + dot(r, vec3(-0.0721527, -0.112961, 1.2264))),
                    0.0, 1.0);
            }

            COLOR = vec4(shown, 1.0);
        }
        """;

    private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code } };
    private readonly ColorRect _whole = new() { Name = "Whole", MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>A picture laid out as nothing, until it is given bands and a look.</summary>
    public StereoCompose()
    {
        Name = "Stereo";
        Disable3D = true;
        GuiDisableInput = true;
        TransparentBg = false;
        CanvasItemDefaultTextureFilter = DefaultCanvasItemTextureFilter.Nearest;
        RenderTargetUpdateMode = UpdateMode.Disabled;
        _whole.Material = _material;
        AddChild(_whole);
    }

    /// <summary>
    /// Makes the window's picture from the eyes' pictures <paramref name="left"/> and <paramref name="right"/>, each
    /// <paramref name="size"/> of the window's pixels, laid out as <paramref name="look"/> has it.
    /// </summary>
    public void Show(Texture2D left, Texture2D right, Vector2I size, StereoLook look)
    {
        if (Size != size)
            Size = size;
        _whole.Size = size;
        _material.SetShaderParameter("left_eye", left);
        _material.SetShaderParameter("right_eye", right);
        _material.SetShaderParameter("layout", look.Layout switch
        {
            StereoLayout.TopAndBottom => 2,
            StereoLayout.Anaglyph => 3,
            _ => 1,
        });
        _material.SetShaderParameter("eyes", look.SwapEyes ? -1f : 1f);
        RenderTargetUpdateMode = look.IsOn ? UpdateMode.Always : UpdateMode.Disabled;
    }
}
