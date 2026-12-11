using Engine.World;
using Godot;

namespace Engine.Core;

/// <summary>
/// The pictures the game is drawn in while it is shown in stereo 3D (<see cref="StereoLook"/>). The room is drawn in
/// bands of depth, each thing in the band of the depth the room gives it: the backdrop far behind, the mid-ground just
/// behind, and the room's tiles, everything standing in it and every screen laid over it near, at the screen. The far
/// and mid bands are pictures of their own, sharing the game's world. Each eye's picture is then the near band drawn
/// over those two moved apart for that eye, so that whatever the near band draws over them (light added, colours
/// multiplied, the picture read back) is drawn as it is when the game is one picture. The game's picture is the left
/// eye's; the right eye's is a picture sharing its world and its screens.
/// </summary>
public sealed partial class StereoBands : Node
{
    /// <summary>The cull layers: each band's, each eye's backdrop's, and all of them.</summary>
    public const uint Near = 1, Mid = 2, Far = 4, LeftBehind = 8, RightBehind = 16, All = uint.MaxValue;

    /// <summary>The depth from which a thing is in the near band: the room's tiles and everything in front of them.</summary>
    public const int NearFrom = RoomDepth.Tiles;

    /// <summary>The depth from which a thing is in the mid band, if not nearer: what lies just behind the room's tiles.</summary>
    public const int MidFrom = RoomDepth.BehindRoom;

    private readonly GamePicture _picture;
    private readonly EyeBehind _leftBehind, _rightBehind;

    /// <summary>The screens laid over the room that the right eye's picture shows, each by its canvas.</summary>
    private readonly Dictionary<Rid, CanvasLayer> _screens = [];

    private bool _on;
    private float _separation;

    /// <summary>Bands for <paramref name="picture"/>, which draw nothing until the picture is shown in stereo.</summary>
    public StereoBands(GamePicture picture)
    {
        _picture = picture;
        Name = "StereoBands";
        MidPicture = Band("Mid", Mid, transparent: true);
        FarPicture = Band("Far", Far, transparent: false);
        RightPicture = Band("Right", Near | RightBehind, transparent: false);
        AddChild(FarPicture);
        AddChild(MidPicture);
        AddChild(RightPicture);
        _leftBehind = new EyeBehind(this, LeftBehind, 1) { Name = "LeftBehind", Visible = false };
        _rightBehind = new EyeBehind(this, RightBehind, -1) { Name = "RightBehind", Visible = false };
        AddChild(_leftBehind);
        AddChild(_rightBehind);
    }

    /// <summary>The picture of what lies just behind the room's tiles, see-through where nothing of it is drawn.</summary>
    public SubViewport MidPicture { get; }

    /// <summary>The picture of what lies far behind the room: the backdrop, and the colour wherever nothing is drawn.</summary>
    public SubViewport FarPicture { get; }

    /// <summary>The right eye's picture; the left eye's is the game's.</summary>
    public SubViewport RightPicture { get; }

    private static SubViewport Band(string name, uint mask, bool transparent) => new()
    {
        Name = name,
        TransparentBg = transparent,
        Disable3D = true,
        GuiDisableInput = true,
        CanvasCullMask = mask,
        CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
        Size2DOverrideStretch = true,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
    };

    /// <summary>The band a thing drawn at the depth <paramref name="z"/> is in.</summary>
    public static uint BandOf(int z) => z >= NearFrom ? Near : z >= MidFrom ? Mid : Far;

    /// <summary>
    /// Draws the bands and the right eye from now on, the eyes seeing the backdrop <paramref name="separation"/> of the
    /// game's pixels apart, or draws them no more, the game's picture drawing everything again.
    /// </summary>
    public void Switch(bool on, float separation)
    {
        _separation = separation;
        if (on == _on)
            return;
        _on = on;
        _picture.CanvasCullMask = on ? Near | LeftBehind : All;
        SubViewport.UpdateMode mode = on ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        MidPicture.RenderTargetUpdateMode = mode;
        FarPicture.RenderTargetUpdateMode = mode;
        RightPicture.RenderTargetUpdateMode = mode;
        // Off, the game's picture draws every layer again: what the eyes see behind is drawn no more.
        _leftBehind.Visible = on;
        _rightBehind.Visible = on;
        if (on)
        {
            Follow();
            return;
        }

        foreach ((Rid canvas, CanvasLayer layer) in _screens)
        {
            if (IsInstanceValid(layer) && layer.IsInsideTree())
                RenderingServer.ViewportRemoveCanvas(RightPicture.GetViewportRid(), canvas);
        }

        _screens.Clear();
    }

    /// <inheritdoc/>
    public override void _Ready()
    {
        MidPicture.World2D = _picture.World2D;
        FarPicture.World2D = _picture.World2D;
        RightPicture.World2D = _picture.World2D;
        // Last of all, once whatever moves things on the frame has moved them.
        ProcessPriority = int.MaxValue;
    }

    /// <summary>Puts each thing drawn in its band, and lays the pictures out as the game's is, every frame they are drawn.</summary>
    public override void _Process(double delta)
    {
        if (!_on)
            return;
        Follow();
        int count = _picture.GetChildCount(includeInternal: true);
        for (int index = 0; index < count; index++)
            Sort(_picture.GetChild(index, includeInternal: true), 0);
        ShowScreens();
    }

    /// <summary>Lays the pictures out as the game's is: the same size, the same pixels and the same placing of the standard screen.</summary>
    private void Follow()
    {
        foreach (SubViewport band in (ReadOnlySpan<SubViewport>)[MidPicture, FarPicture, RightPicture])
        {
            if (band.Size != _picture.Size)
                band.Size = _picture.Size;
            if (band.Size2DOverride != _picture.Size2DOverride)
                band.Size2DOverride = _picture.Size2DOverride;
            if (band.CanvasTransform != _picture.CanvasTransform)
                band.CanvasTransform = _picture.CanvasTransform;
        }

        _leftBehind.Follow(_picture, _separation);
        _rightBehind.Follow(_picture, _separation);
    }

    /// <summary>
    /// Has the right eye's picture show every screen laid over the room that the game's picture shows, as it places and
    /// stacks it, and no other.
    /// </summary>
    private void ShowScreens()
    {
        Rid right = RightPicture.GetViewportRid();
        var seen = new HashSet<Rid>();
        void Find(Node node)
        {
            int count = node.GetChildCount(includeInternal: true);
            for (int index = 0; index < count; index++)
            {
                Node child = node.GetChild(index, includeInternal: true);
                if (child is Viewport or StereoBands)
                    continue;
                if (child is CanvasLayer layer)
                {
                    Rid canvas = layer.GetCanvas();
                    seen.Add(canvas);
                    if (_screens.TryAdd(canvas, layer))
                        RenderingServer.ViewportAttachCanvas(right, canvas);
                    // The layer's own placing: one that follows the picture is placed after the world's, as the server does.
                    RenderingServer.ViewportSetCanvasTransform(right, canvas, layer.Transform);
                    RenderingServer.ViewportSetCanvasStacking(right, canvas, layer.Layer, layer.GetIndex());
                }

                Find(child);
            }
        }

        Find(_picture);
        foreach ((Rid gone, CanvasLayer layer) in _screens.Where(screen => !seen.Contains(screen.Key)).ToList())
        {
            // A screen that has left the tree has had its canvas freed, and every picture let go of it with it.
            if (IsInstanceValid(layer) && layer.IsInsideTree())
                RenderingServer.ViewportRemoveCanvas(right, gone);
            _screens.Remove(gone);
        }
    }

    /// <summary>
    /// Puts <paramref name="node"/> and everything under it in the bands they are drawn in, the node's parent drawn at
    /// the depth <paramref name="parentZ"/>, and gives back the bands it and what it holds draw in. A thing that draws
    /// nothing of its own is shown in the bands of what it holds, which it must be for them to be drawn. Lights and
    /// what casts their shadows are the world's, not drawn in a band. A screen laid over the room is a picture of its
    /// own, drawn in the near band; the pictures of the stereo itself are passed over.
    /// </summary>
    private uint Sort(Node node, int parentZ)
    {
        if (node is CanvasLayer or Viewport or StereoBands or Light2D or LightOccluder2D)
            return 0;
        int z = parentZ;
        uint own = 0;
        CanvasItem? item = node as CanvasItem;
        if (item is not null)
        {
            z = item.ZAsRelative ? parentZ + item.ZIndex : item.ZIndex;
            if (Draws(item))
                own = BandOf(z);
        }

        uint under = 0;
        int count = node.GetChildCount(includeInternal: true);
        for (int index = 0; index < count; index++)
            under |= Sort(node.GetChild(index, includeInternal: true), z);
        if (item is null)
            return under;
        uint drawn = own | under;
        if (drawn == 0)
            drawn = BandOf(z);
        if (item.VisibilityLayer != drawn)
            item.VisibilityLayer = drawn;
        return drawn;
    }

    /// <summary>Whether things of <paramref name="item"/>'s kind draw anything of their own, by the kind; asked once a kind.</summary>
    private static bool Draws(CanvasItem item)
    {
        Type kind = item.GetType();
        if (DrawingKinds.TryGetValue(kind, out bool draws))
            return draws;
        draws = item is Sprite2D or AnimatedSprite2D or Polygon2D or Line2D or MeshInstance2D or MultiMeshInstance2D
            or TileMapLayer or GpuParticles2D or CpuParticles2D or BackBufferCopy or Control;
        for (Type? at = kind; !draws && at is not null && at.Namespace?.StartsWith("Godot", StringComparison.Ordinal) != true; at = at.BaseType)
            draws = at.GetMethod("_Draw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly) is not null;
        DrawingKinds[kind] = draws;
        return draws;
    }

    private static readonly Dictionary<Type, bool> DrawingKinds = [];

    /// <summary>
    /// What one eye sees behind the near band: the far and mid bands, each moved for the eye, drawn under everything in
    /// that eye's picture alone. It is drawn in the game's world, which the eye's picture shares, at the very back.
    /// </summary>
    private sealed partial class EyeBehind : Node2D
    {
        private const string Code = """
            shader_type canvas_item;
            render_mode unshaded, blend_disabled;

            // The far band is the texture drawn; the mid band holds its colours as drawn over nothing.
            uniform sampler2D mid_band : filter_nearest, repeat_disable;
            uniform float far_shift = 0.0;
            uniform float mid_shift = 0.0;

            void fragment() {
                vec3 far = texture(TEXTURE, vec2(UV.x + far_shift, UV.y)).rgb;
                vec4 mid = texture(mid_band, vec2(UV.x + mid_shift, UV.y));
                COLOR = vec4(mid.rgb + (1.0 - mid.a) * far, 1.0);
            }
            """;

        private static readonly Shader Look = new() { Code = Code };
        private readonly StereoBands _bands;
        private readonly float _side;
        private readonly ShaderMaterial _material = new() { Shader = Look };
        private Rect2 _area;

        /// <summary>What the eye shown by <paramref name="layer"/> sees behind, the left eye's moved by <paramref name="side"/> 1, the right's by -1.</summary>
        public EyeBehind(StereoBands bands, uint layer, float side)
        {
            _bands = bands;
            _side = side;
            VisibilityLayer = layer;
            ZIndex = (int)RenderingServer.CanvasItemZMin;
            ZAsRelative = false;
            LightMask = 0;
            Material = _material;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        /// <summary>Covers <paramref name="picture"/>, seeing the bands <paramref name="separation"/> of the game's pixels apart from the other eye.</summary>
        public void Follow(GamePicture picture, float separation)
        {
            Vector2 size = picture.Size2DOverride;
            var area = new Rect2(-picture.CanvasTransform.Origin, size);
            if (area != _area)
            {
                _area = area;
                QueueRedraw();
            }

            // Each eye sees half the separation, in whole pixels of the window so the game's pixels keep their edges.
            float scale = size.X > 0 ? picture.Size.X / size.X : 1;
            float width = Math.Max(1, picture.Size.X);
            _material.SetShaderParameter("mid_band", _bands.MidPicture.GetTexture());
            _material.SetShaderParameter("far_shift", _side * MathF.Round(separation * scale / 2f) / width);
            _material.SetShaderParameter("mid_shift", _side * MathF.Round(separation * scale / 4f) / width);
        }

        public override void _Draw() => DrawTextureRect(_bands.FarPicture.GetTexture(), _area, tile: false);
    }
}
