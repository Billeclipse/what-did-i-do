using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// The dream at dusk (design-art option A, G3). Sits in the world canvas after the map and objects and before the people,
/// so the people and every signal stay at full brightness above it. The Projections' cones (the sim's own polygons, via
/// <see cref="ActorsView.DrawLights"/>) are drawn into a light-mask viewport that follows the main camera; the dusk shader
/// then lights the map with max(layer ambient, light), capped. Exists because Godot's Light2D occlusion would differ
/// from what perception uses, and its additive lights burn out where cones overlap. The layer's tint fades in over about
/// a second after a layer change. Allocates nothing per frame.
/// </summary>
public partial class DuskLayer : Node2D
{
    private static readonly StringName AmbientParameter = "ambient";
    private static readonly StringName DesaturateParameter = "desaturate";
    private static readonly StringName LightParameter = "light_tex";

    private World? _world;
    private Viewport? _main;
    private SubViewport? _mask;
    private ShaderMaterial? _material;
    private Rect2 _cover;
    private Vector3 _ambient = new(-1, -1, -1);
    private float _desaturate = -1f;

    /// <summary>The ambient tint (rgb) and desaturation last sent to the shader (read by the smoke test).</summary>
    public Vector3 Ambient => _ambient;
    public float Desaturate => _desaturate;

    public void Bind(World world, ActorsView actors, LevelObjectsView objects)
    {
        _world = world;
        _main = GetViewport();
        ProcessPriority = 1000; // after the camera moved, so the mask lines up with this frame's view
        _mask = new SubViewport
        {
            TransparentBg = false,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Size = VisibleSize(),
        };
        _mask.World2D = new World2D(); // its own canvas: the mask never shows in the game view
        AddChild(_mask);
        _mask.AddChild(new DrawNode { OnDraw = actors.DrawLights });
        // Added to the cones (the shader caps the sum): a cone is what a Projection sees, so nothing may darken it.
        _mask.AddChild(new DrawNode { OnDraw = objects.DrawLights, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } });
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/dusk.gdshader") };
        _material.SetShaderParameter(LightParameter, _mask.GetTexture());
        Material = _material;
        var margin = 64 * Palette.Tile;
        _cover = new Rect2(-margin, -margin, (world.Map.Width * Palette.Tile) + (2 * margin), (world.Map.Height * Palette.Tile) + (2 * margin));
        Apply(1f);
    }

    public override void _Process(double delta)
    {
        if (_mask is null) return;
        var size = VisibleSize();
        if (_mask.Size != size) _mask.Size = size;
        _mask.CanvasTransform = _main!.CanvasTransform;
        Apply((float)Math.Min(1, delta * 3));
    }

    public override void _Draw() => DrawRect(_cover, Colors.White);

    private Vector2I VisibleSize()
    {
        var s = (_main ?? GetViewport()).GetVisibleRect().Size;
        return new Vector2I(Math.Max(1, (int)s.X), Math.Max(1, (int)s.Y));
    }

    /// <summary>Moves the shown tint towards the current layer's; pushes a uniform only when it changed.</summary>
    private void Apply(float blend)
    {
        var (tint, desaturate) = Palette.Dusk(_world!.State.Layer.Number);
        var target = new Vector3(tint.R, tint.G, tint.B);
        var ambient = _ambient.X < 0 ? target : _ambient.Lerp(target, blend);
        var grey = _desaturate < 0 ? desaturate : Mathf.Lerp(_desaturate, desaturate, blend);
        if (ambient.DistanceTo(_ambient) >= 0.002f)
        {
            _ambient = ambient;
            _material!.SetShaderParameter(AmbientParameter, ambient);
        }

        if (MathF.Abs(grey - _desaturate) >= 0.002f)
        {
            _desaturate = grey;
            _material!.SetShaderParameter(DesaturateParameter, grey);
        }
    }
}
