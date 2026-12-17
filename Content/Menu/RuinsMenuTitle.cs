using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal sealed class RuinsMenuTitle
{
    public const int WallpaperIndex = 1;
    private const string ArtPath = "Luxcinder/Content/Menu/WallpaperMotion/";
    private const float ArtPixelsPerTexel = 6f;
    private const double FloatPeriod = 7.5;
    // The two pieces and the pillar matte share MenuBackground2's 2560 × 1440 coordinates.
    private static readonly Vector2 ArtSize = new(2560f, 1440f);
    private static readonly Vector2 TitleOrigin = new(883f, 451f);
    private static readonly Vector2 PillarOrigin = new(960f, 384f);

    private readonly Texture2D _title = ModContent.Request<Texture2D>(ArtPath + "RuinsTitle", AssetRequestMode.ImmediateLoad).Value;
    private readonly Texture2D _pillar = ModContent.Request<Texture2D>(ArtPath + "RuinsPillarMask", AssetRequestMode.ImmediateLoad).Value;
    private readonly Color[] _titlePixels;
    private readonly Color[] _pillarPixels;
    private Vector2 _drawOrigin;
    private Vector2 _uiOrigin;
    private float _artToUi;

    public RuinsMenuTitle()
    {
        _titlePixels = new Color[_title.Width * _title.Height];
        _title.GetData(_titlePixels);
        _pillarPixels = new Color[_pillar.Width * _pillar.Height];
        _pillar.GetData(_pillarPixels);
    }

    public void Prepare(Viewport viewport, double seconds, float opacity)
    {
        float phase = (float)(seconds % FloatPeriod / FloatPeriod) * MathHelper.TwoPi;
        Vector2 drift = new(8f * MathF.Sin(phase + 0.65f), 23f * MathF.Sin(phase));
        _drawOrigin = TitleOrigin + drift - new Vector2(0f, 22f * (1f - opacity));

        // The glass shader uses a centered cover crop in viewport pixels. Menu input uses UI coordinates.
        Vector2 screen = new(viewport.Width, viewport.Height);
        float cover = MenuGlass.CoverScale(ArtSize, screen);
        Matrix screenToUi = Matrix.Invert(Main.UIScaleMatrix);
        _uiOrigin = Vector2.Transform((screen - ArtSize * cover) * 0.5f, screenToUi);
        _artToUi = cover * screenToUi.M11;
    }

    public void Bind(Effect effect, float focus, float pressDepth, float flare)
    {
        effect.Parameters["uRuinsTitle"].SetValue(_title);
        effect.Parameters["uRuinsPillarMask"].SetValue(_pillar);
        effect.Parameters["uRuinsTitleRect"].SetValue(ArtRect(_drawOrigin, new Vector2(_title.Width, _title.Height) * ArtPixelsPerTexel));
        effect.Parameters["uRuinsPillarRect"].SetValue(ArtRect(PillarOrigin, new Vector2(_pillar.Width, _pillar.Height)));
        effect.Parameters["uRuinsTitleResponse"].SetValue(new Vector3(focus, pressDepth, flare));
    }

    public Rectangle Bounds(bool resting)
    {
        Vector2 topLeft = ToUi(resting ? TitleOrigin : _drawOrigin);
        Vector2 bottomRight = topLeft + new Vector2(_title.Width, _title.Height) * (ArtPixelsPerTexel * _artToUi);
        int left = (int)MathF.Floor(topLeft.X);
        int top = (int)MathF.Floor(topLeft.Y);
        return new Rectangle(left, top, (int)MathF.Ceiling(bottomRight.X) - left, (int)MathF.Ceiling(bottomRight.Y) - top);
    }

    public LogoHitRegion HitRegion => new(
        new LogoAlphaRegion(ToUi(_drawOrigin), ArtPixelsPerTexel * _artToUi, _title.Width, _title.Height, _titlePixels),
        new LogoAlphaRegion(ToUi(PillarOrigin), _artToUi, _pillar.Width, _pillar.Height, _pillarPixels));

    public Vector2 FocusPoint => ToUi(_drawOrigin + new Vector2(114.5f, 72.5f) * ArtPixelsPerTexel);
    public Vector2 VersionAnchor => ToUi(_drawOrigin + new Vector2(109f, 84f) * ArtPixelsPerTexel);

    private Vector2 ToUi(Vector2 artPoint) => _uiOrigin + artPoint * _artToUi;

    private static Vector4 ArtRect(Vector2 origin, Vector2 size) =>
        new(origin.X / ArtSize.X, origin.Y / ArtSize.Y, size.X / ArtSize.X, size.Y / ArtSize.Y);
}
