using Godot;

namespace OstatniaLawka;

/// Brzegi kadru zakreskowane czerwonym długopisem. Pulsuje, gdy podejrzenie przekracza połowę.
public partial class Vignette : ColorRect
{
    const string Code = @"
shader_type canvas_item;
uniform float strength = 0.0;
void fragment() {
    vec2 p = UV * 2.0 - vec2(1.0);
    float edge = smoothstep(0.78, 1.32, length(p * vec2(0.90, 0.94)));
    float stripe = abs(fract((FRAGCOORD.x + FRAGCOORD.y * 0.85) / 12.0) - 0.5) * 2.0;
    float hatch = smoothstep(0.55, 0.95, stripe);
    COLOR = vec4(0.74, 0.11, 0.08, edge * strength * (0.55 + 0.35 * hatch));
}
";
    ShaderMaterial _mat = null!;
    float _level, _phase;

    public Vignette()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        _mat = new ShaderMaterial { Shader = new Shader { Code = Code } };
        Material = _mat;
    }

    public void Reset()
    {
        _level = 0f;
        _phase = 0f;
        Visible = false;
    }

    public void Tick(float dt)
    {
        float s = G.S.Suspicion;
        _level = MeshKit.Damp(_level, Mathf.Clamp((s - 0.5f) * 2f, 0f, 1f), 9f, dt);
        bool on = _level > 0.01f;
        if (Visible != on) Visible = on;
        if (!on) return;
        _phase += dt * Mathf.Lerp(5f, 12f, _level);
        float pulse = 0.78f + 0.22f * Mathf.Sin(_phase);
        _mat.SetShaderParameter("strength", (0.25f + 0.75f * _level) * pulse);
    }
}
