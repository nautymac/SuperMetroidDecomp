using Godot;

namespace Engine.Core;

/// <summary>
/// The picture the game is drawn into: everything of a session is drawn here, at the window's resolution, and the window
/// shows the picture (<see cref="Shown"/>) as it is or drawn through a filter (<see cref="Filter"/>). A game shown in a
/// window has its picture fitted to it (<see cref="Fit"/>); one that is not, as in the engine's checks, has a picture laid
/// out as the window's own canvas is, and nothing shows it.
/// </summary>
public partial class GamePicture : SubViewport
{
    private readonly PictureShown _shown;
    private readonly StereoBands _bands;
    private StereoLook _stereo;
    private bool _fitted;

    /// <summary>A picture not yet fitted to a window.</summary>
    public GamePicture()
    {
        Name = "Picture";
        CanvasItemDefaultTextureFilter = DefaultCanvasItemTextureFilter.Nearest;
        Size2DOverrideStretch = true;
        _shown = new PictureShown(this) { Name = "Shown" };
        _bands = new StereoBands(this);
        AddChild(_bands);
    }

    /// <summary>
    /// How the picture is shown in stereo 3D: as one picture while it is off, or as each eye's picture drawn over the
    /// bands of depth behind the room (<see cref="StereoBands"/>), laid out as it asks. The picture is then the left eye's.
    /// </summary>
    public StereoLook Stereo
    {
        get => _stereo;
        set
        {
            if (value == _stereo)
                return;
            _stereo = value;
            _bands.Switch(value.IsOn, value.Separation);
            _shown.Restereo();
        }
    }

    /// <summary>What the window shows of the picture, put in the window's own canvas by whatever shows the game.</summary>
    public Node2D Shown => _shown;

    /// <summary>
    /// The filter the window shows the picture through, or none to show it as it is. A filter is only shown here, and
    /// set aside when another takes its place: whatever made it keeps it, to show again, and frees it.
    /// </summary>
    public PictureFilter? Filter
    {
        get => _shown.Filter;
        set => _shown.Filter = value;
    }

    /// <summary>
    /// Fits the picture to a window that shows <paramref name="size"/> of the game's pixels, each
    /// <paramref name="scale"/> of the window's across, the standard screen <paramref name="margin"/> from its top left.
    /// </summary>
    public void Fit(Vector2I size, int scale, Vector2 margin)
    {
        _fitted = true;
        Size = size * scale;
        Size2DOverride = size;
        CanvasTransform = new Transform2D(0, margin);
        RenderTargetUpdateMode = UpdateMode.Always;
        _shown.Fit(size, scale);
    }

    /// <summary>Unfitted, the picture is laid out as the window's own canvas is.</summary>
    public override void _EnterTree()
    {
        if (_fitted)
            return;
        Window window = GetWindow();
        Size = window.Size;
        Size2DOverride = (Vector2I)window.GetVisibleRect().Size;
    }

    /// <summary>How many pixels across and down the picture <paramref name="item"/> is drawn in has: the game's picture, or a window.</summary>
    public static Vector2I PixelsAround(CanvasItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.GetViewport() switch
        {
            SubViewport picture => picture.Size,
            Window window => window.Size,
            { } other => throw new InvalidOperationException($"{item.Name} is drawn in a {other.GetType().Name}, which is no picture of a known size."),
        };
    }

    /// <summary>
    /// What the window shows of the picture: drawn over the window's canvas from its top left to the size of the game's
    /// picture in its pixels, as it is, or through the filter set, which then draws it. The filter is its maker's: one
    /// freed by its maker leaves the picture, which lets it go at once and is drawn as it is until it is given another
    /// (#4724).
    /// </summary>
    private sealed partial class PictureShown : Node2D
    {
        private readonly GamePicture _picture;
        private readonly StereoCompose _compose = new();
        private readonly Action _filterLeaving;
        private PictureFilter? _filter;
        private Vector2I _size;
        private int _scale;

        public PictureShown(GamePicture picture)
        {
            _picture = picture;
            _filterLeaving = LetFilterGo;
            AddChild(_compose);
        }

        /// <summary>What the window is shown: the game's picture, or while it is shown in stereo the eyes' pictures made from it.</summary>
        private Texture2D Picture => _picture.Stereo.IsOn ? _compose.GetTexture() : _picture.GetTexture();

        /// <summary>Shows the picture in stereo as it is now asked, or as one picture.</summary>
        public void Restereo()
        {
            Compose();
            if (_scale > 0)
                _filter?.Show(Picture, _size, _scale);
            QueueRedraw();
        }

        /// <summary>Gives the eyes' picture the bands as the picture is now laid out.</summary>
        private void Compose()
        {
            _compose.Show(_picture.GetTexture(), _picture._bands.RightPicture.GetTexture(), _picture.Size, _picture.Stereo);
        }

        public PictureFilter? Filter
        {
            get => _filter;
            set
            {
                if (ReferenceEquals(_filter, value))
                    return;
                if (_filter is { } old)
                {
                    old.TreeExiting -= _filterLeaving;
                    RemoveChild(old);
                }

                _filter = value;
                if (value is not null)
                {
                    AddChild(value);
                    value.TreeExiting += _filterLeaving;
                    if (_scale > 0)
                        value.Show(Picture, _size, _scale);
                }

                QueueRedraw();
            }
        }

        /// <summary>Lets go of the filter as it leaves the picture by any way but its being replaced here: its maker freeing it.</summary>
        private void LetFilterGo()
        {
            _filter = null;
            QueueRedraw();
        }

        public void Fit(Vector2I size, int scale)
        {
            (_size, _scale) = (size, scale);
            Compose();
            _filter?.Show(Picture, size, scale);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_filter is null && _scale > 0)
                DrawTextureRect(Picture, new Rect2(Vector2.Zero, _size), tile: false);
        }
    }
}
