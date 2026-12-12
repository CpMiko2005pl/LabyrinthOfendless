#ifndef LABYRINTH_SKY_INCLUDED
#define LABYRINTH_SKY_INCLUDED

// The sky of the labyrinth as a function of the view direction: a heavy overcast in two
// drifting layers, lighter toward the sun, a dim moon and a few stars in the gaps at night,
// a horizon that dissolves into the fog, and the Beacon. Include after Core.hlsl and
// LabyrinthFog.hlsl. Labyrinth/Sky draws it as the skybox; Hidden/Labyrinth/Sky Cube Face
// draws it into the cubemap that wet stone and puddles reflect.
//
// Globals, set every frame by AtmosphereSystem (Scripts/Environment):
//   _LabyrinthSkyZenith     rgb: the cloud deck overhead
//   _LabyrinthSkyHorizon    rgb: the cloud deck low in the sky
//   _LabyrinthSkyUpper      rgb: what shows through the gaps between the clouds
//   _LabyrinthSkyGround     rgb: below the horizon (reflections only)
//   _LabyrinthSunGlow       rgb: glow of the sun behind the clouds, a: how much the whole
//                           sky brightens on the sun's side
//   _LabyrinthMoonGlow      rgb: glow of the moon behind the clouds, a: brightness of its disc
//   _LabyrinthSunDir        xyz: unit vector toward the sun (below the horizon at night)
//   _LabyrinthMoonDir       xyz: unit vector toward the moon
//   _LabyrinthCloudOffset   xy: drift of the low layer, zw: drift of the high layer, in tiles
//   _LabyrinthCloudParams   x: share of the sky left open as gaps, y: stars 0..1,
//                           z: brightness of thin cloud, w: brightness of thick cloud
//   _LabyrinthBeaconDir     xyz: horizontal unit vector toward the Beacon, w: its brightness
//   _LabyrinthBeaconColor   rgb: colour of the Beacon
//   _LabyrinthNoise         the 4-channel world noise (declared in LabyrinthFog.hlsl)

half4 _LabyrinthSkyZenith;
half4 _LabyrinthSkyHorizon;
half4 _LabyrinthSkyUpper;
half4 _LabyrinthSkyGround;
half4 _LabyrinthSunGlow;
half4 _LabyrinthMoonGlow;
float4 _LabyrinthSunDir;
float4 _LabyrinthMoonDir;
float4 _LabyrinthCloudOffset;
float4 _LabyrinthCloudParams;
float4 _LabyrinthBeaconDir;
half4 _LabyrinthBeaconColor;

// The cloud layers lie on planes above the viewer. This is how far out a direction meets
// them, in units of about ten degrees at the zenith; it stays finite at the horizon.
#define SKY_PLANE_FLATTEN 0.18
// Tiles of the noise per plane unit. The low layer makes the big masses.
#define SKY_LOW_SCALE 0.11
#define SKY_HIGH_SCALE 0.43
#define SKY_STAR_CELLS 14.0

// The Beacon: tangent of the elevation at which the column enters the clouds, and the
// tangents of the half-widths of its core, of the soft body of the column and of the two
// glows around it. The core is about a degree across: a column far away, not a line.
#define BEACON_TOP 0.60
#define BEACON_CORE 0.009
#define BEACON_BODY 0.028
#define BEACON_GLOW 0.06
#define BEACON_HAZE 0.2
// Size of the patch of cloud the column lights from inside where it enters the deck.
#define BEACON_CLOUD 0.26

float2 LabyrinthHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// Sharp stars on a grid over the cloud plane: about one cell in six holds one.
half LabyrinthStars(float2 plane)
{
    float2 grid = plane * SKY_STAR_CELLS;
    float2 cell = floor(grid);
    float2 inCell = frac(grid) - 0.5;
    float2 random = LabyrinthHash22(cell);
    half brightness = saturate((frac(random.x * 37.3 + random.y * 11.7) - 0.84) / 0.16);
    float2 offset = (random - 0.5) * 0.4;
    // About a pixel and a half across at any resolution and field of view: the size of a
    // pixel overhead, in cells. No screen-space derivative, so it may sit inside a branch.
    float pixel = 2.0 / (unity_CameraProjection._m11 * _ScreenParams.y * SKY_PLANE_FLATTEN) * SKY_STAR_CELLS;
    float size = clamp(pixel * 1.5, 0.05, 0.3);
    half star = saturate(1.0 - length(inCell - offset) / size);
    return star * star * brightness * brightness;
}

// Where a direction lies relative to the Beacon.
struct LabyrinthBeaconView
{
    half front;        // 1 looking toward the Beacon's side of the world, 0 away from it
    float azimuth;     // tangent of the horizontal angle off the Beacon
    float elevation;   // tangent of the angle above the horizon
};

LabyrinthBeaconView LabyrinthLookAtBeacon(float3 dir)
{
    LabyrinthBeaconView view;
    float2 toBeacon = _LabyrinthBeaconDir.xz;
    float along = dot(dir.xz, toBeacon);
    float side = dir.x * toBeacon.y - dir.z * toBeacon.x;
    view.front = smoothstep(0.0, 0.25, along);
    view.azimuth = abs(side) / max(along, 0.05);
    view.elevation = dir.y / max(length(dir.xz), 0.05);
    return view;
}

// The clouds gather over the Beacon: heavier and darker there, with no gaps. The pale
// column stands out against them even in the middle of a bright day.
half LabyrinthBeaconGather(LabyrinthBeaconView view)
{
    return view.front * exp(-view.azimuth * view.azimuth / (0.4 * 0.4)) * smoothstep(1.6, 0.5, view.elevation);
}

// The pale column on the horizon and the clouds it lights from inside. `density` is the
// cloud density along the direction, `shade` how thick the cloud looks there, `fog` how
// much of the sky the fog hides.
half3 LabyrinthBeacon(LabyrinthBeaconView view, half density, half shade, half fog)
{
    half column = smoothstep(BEACON_TOP + 0.14, BEACON_TOP - 0.2, view.elevation) * smoothstep(-0.04, 0.02, view.elevation);

    // The light scatters more the higher it climbs through the haze: the column widens a
    // little toward the clouds, and the moving cloud above makes its brightness breathe
    // unevenly along its length, so it never reads as a drawn line.
    float spread = 1.0 + 0.6 * saturate(view.elevation / BEACON_TOP);
    float a = view.azimuth / spread;
    half core = exp(-a * a / (BEACON_CORE * BEACON_CORE));
    half body = exp(-a * a / (BEACON_BODY * BEACON_BODY));
    half glow = exp(-a / BEACON_GLOW) * 0.14 + exp(-a / BEACON_HAZE) * 0.04;
    half grain = 0.85 + 0.3 * density;

    // Where it enters the deck the column lights the cloud around it, more where the cloud
    // is dense, with a wide faint halo beyond.
    float2 fromTop = float2(view.azimuth, (view.elevation - BEACON_TOP) * 0.7);
    half entry = dot(fromTop, fromTop) / (BEACON_CLOUD * BEACON_CLOUD);
    half inside = (exp(-entry) * 0.22 + exp(-entry * 0.2) * 0.05) * lerp(0.55, 1.25, shade);

    // Fog swallows the core first and spreads the rest into a wider glow, so the Beacon can
    // still be found through it.
    half light = (core * 0.8 * lerp(1.0, 0.35, fog) + body * 0.3 * lerp(1.0, 0.7, fog) + glow * (1.0 + 2.0 * fog)) * column * grain
        + inside * lerp(1.0, 0.6, fog);
    return _LabyrinthBeaconColor.rgb * (_LabyrinthBeaconDir.w * view.front * light);
}

// `sharp` adds what only the screen can show: the disc of the moon and the stars.
half3 LabyrinthSkyColor(float3 dir, bool sharp)
{
    float up = max(dir.y, 0.0);
    float2 plane = dir.xz / (up + SKY_PLANE_FLATTEN);

    // -------------------------------------------------------------------------------------
    // Clouds. The noise channels already hold fractal noise of four sizes, so two reads
    // give eight octaves. A third read, a step toward the light, shades the big masses.
    // -------------------------------------------------------------------------------------
    float2 uvLow = plane * SKY_LOW_SCALE + _LabyrinthCloudOffset.xy;
    half4 low = SAMPLE_TEXTURE2D_LOD(_LabyrinthNoise, sampler_LinearRepeat, uvLow, 0);
    float2 uvHigh = plane * SKY_HIGH_SCALE + _LabyrinthCloudOffset.zw + (low.ga - 0.5) * 0.05;
    half4 high = SAMPLE_TEXTURE2D_LOD(_LabyrinthNoise, sampler_LinearRepeat, uvHigh, 0);

    float2 towardLight = normalize(_LabyrinthFogLightDir.xz + float2(0.0001, 0.0)) * 0.035;
    half lowTowardLight = SAMPLE_TEXTURE2D_LOD(_LabyrinthNoise, sampler_LinearRepeat, uvLow + towardLight, 0).r;

    LabyrinthBeaconView beacon = LabyrinthLookAtBeacon(dir);
    half gather = LabyrinthBeaconGather(beacon);

    // One heavy deck: the big, slow masses carry most of the variation and the high layer
    // only softens it. The shading runs over the whole range of the density, so thinner and
    // thicker parts merge without edges (the brightness of the two lies close together, see
    // SkyAmbient.ThinCloud and ThickCloud).
    half density = low.r * 0.5 + low.a * 0.2 + high.r * 0.15 + high.g * 0.1 + high.b * 0.05;
    density = saturate((density - 0.25) * 2.0 + gather * 0.35);
    half shade = smoothstep(0.0, 1.0, density);
    // A mass is a little brighter on the side where it thins out toward the light.
    half rim = saturate((low.r - lowTowardLight) * 2.5);

    // Gaps open only at night (_LabyrinthCloudParams.x is below zero by day).
    half gapEdge = _LabyrinthCloudParams.x;
    half gap = 1.0 - smoothstep(gapEdge, gapEdge + 0.16, density);

    half3 deck = lerp(_LabyrinthSkyHorizon.rgb, _LabyrinthSkyZenith.rgb, sqrt(up));
    deck *= lerp(_LabyrinthCloudParams.z, _LabyrinthCloudParams.w, shade) * (1.0 + 0.08 * rim) * (1.0 - 0.22 * gather);

    half sunAmount = dot(dir, _LabyrinthSunDir.xyz);
    deck *= 1.0 + _LabyrinthSunGlow.a * sunAmount;

    half3 color = lerp(deck, _LabyrinthSkyUpper.rgb, gap);

    // -------------------------------------------------------------------------------------
    // Sun and moon behind the clouds: a wide, soft glow that thicker cloud dims a little.
    // Keep `through` and the glow in step with SkyAmbient.Radiance.
    // -------------------------------------------------------------------------------------
    half through = lerp(0.85, 0.55, shade);
    half sunFacing = saturate(sunAmount);
    half sunGlow = pow(sunFacing, 8.0) * 0.6 + pow(sunFacing, 48.0) * 0.4;
    color += _LabyrinthSunGlow.rgb * (sunGlow * through);

    half moonAmount = dot(dir, _LabyrinthMoonDir.xyz);
    half moonFacing = saturate(moonAmount);
    half moonGlow = pow(moonFacing, 24.0) * 0.5 + pow(moonFacing, 220.0) * 1.2;
    color += _LabyrinthMoonGlow.rgb * (moonGlow * through);

    if (sharp)
    {
        // The disc: clear in a gap, a dim smudge through thin cloud, gone behind thick cloud.
        half disc = smoothstep(0.99972, 0.99982, moonAmount);
        color += _LabyrinthMoonGlow.rgb * (_LabyrinthMoonGlow.a * disc * lerp(0.1 * (1.0 - shade), 1.0, gap));

        if (_LabyrinthCloudParams.y > 0.001)
        {
            color += half3(0.8, 0.88, 1.0) * (LabyrinthStars(plane) * gap * _LabyrinthCloudParams.y);
        }
    }

    // -------------------------------------------------------------------------------------
    // Lightning lights the deck from inside: a wide glow around the flash, brighter where
    // the cloud is thick and on the edges of the masses, and a faint flicker over the
    // whole sky. The gaps stay dark. Between flashes _LabyrinthLightning.w is zero.
    // -------------------------------------------------------------------------------------
    if (_LabyrinthLightning.w > 0.0001)
    {
        half flashFacing = saturate(dot(dir, _LabyrinthLightning.xyz));
        half flashGlow = pow(flashFacing, 12.0) * (0.4 + 1.4 * shade) + flashFacing * flashFacing * 0.3 + 0.08;
        color += _LabyrinthLightningColor.rgb * (_LabyrinthLightning.w * flashGlow * (1.0 - 0.7 * gap) * (0.75 + 0.5 * rim));
    }

    // -------------------------------------------------------------------------------------
    // Horizon and Beacon
    // -------------------------------------------------------------------------------------
    half fog = LabyrinthSkyFogAmount(dir);
    color = lerp(color, LabyrinthFogColor(dir), fog);
    color += LabyrinthBeacon(beacon, density, shade, fog);
    return color;
}

#endif
