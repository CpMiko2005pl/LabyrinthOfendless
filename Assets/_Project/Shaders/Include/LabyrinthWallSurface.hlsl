#ifndef LABYRINTH_WALL_SURFACE_INCLUDED
#define LABYRINTH_WALL_SURFACE_INCLUDED

float4 _PristineRoom;

// Surface of Labyrinth/Stone Wall. 13 texture reads per pixel:
//   3 noise (macro, detail, streaks), 3 + 3 for the two stones, 1 far albedo, 3 moss.
//   In Glebia only, one more read: the vein emissive map (skipped where intensity is 0).
// Measured in the Editor at 2560 x 1440 on an RTX 2080 Ti with walls and ground filling the
// screen: about 0.5 ms of frame time more than URP Lit without textures.
// No read depends on another one and there are no loops.

// Noise scales in metres per tile of the 4-channel noise map. Its channels hold patterns
// of 1/3, 1/8, 1/24 and 1/6 of a tile (r, g, b, a), each spread evenly over 0..1.
#define WALL_MACRO_TILE 27.0
#define WALL_DETAIL_TILE 3.7
// Streak noise is squeezed sideways and stretched far down, which turns blobs into strands.
#define WALL_STREAK_TILE float2(7.0, 350.0)

LabyrinthSurfaceOutput LabyrinthEvaluateSurface(LabyrinthSurfaceInput input)
{
    LabyrinthProjection projection = LabyrinthProject(input.positionWS, input.normalWS);
    float2 uv = projection.uv;

    half openness = input.color.r;
    half mossNoise = input.color.b;
    half topDepth = input.color.a * LABYRINTH_TOP_DEPTH_RANGE;
    half heightAboveGround = max(input.positionWS.y, 0.0);
    half side = projection.side;
    half shade = 1.0 - openness;
    float2 roomDelta = abs(TransformWorldToObject(input.positionWS).xz - _PristineRoom.xy);
    bool pristine = all(roomDelta < _PristineRoom.zw);
    half wetness = pristine ? 0.0 : saturate(_LabyrinthWetness);

    // ---------------------------------------------------------------------------------
    // Noise
    // ---------------------------------------------------------------------------------
    half4 macro = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / WALL_MACRO_TILE);
    half4 detail = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / WALL_DETAIL_TILE + float2(0.37, 0.61));
    half4 strands = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / WALL_STREAK_TILE + float2(0.13, 0.71));

    // ---------------------------------------------------------------------------------
    // The two stones
    // ---------------------------------------------------------------------------------
    float2 uvA = uv / _StoneATile;
    half3 albedoA = SAMPLE_TEXTURE2D(_StoneAAlbedo, sampler_StoneAAlbedo, uvA).rgb;
    half3 normalA = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D(_StoneANormal, sampler_StoneAAlbedo, uvA), _StoneACalibration.xy, _StoneANormalStrength);
    half3 maskA = SAMPLE_TEXTURE2D(_StoneAMask, sampler_StoneAAlbedo, uvA).rgb;

    float2 uvB = uv / _StoneBTile + float2(0.31, 0.17);
    half3 albedoB = SAMPLE_TEXTURE2D(_StoneBAlbedo, sampler_StoneAAlbedo, uvB).rgb;
    half3 normalB = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D(_StoneBNormal, sampler_StoneAAlbedo, uvB), _StoneBCalibration.xy, _StoneBNormalStrength);
    half3 maskB = SAMPLE_TEXTURE2D(_StoneBMask, sampler_StoneAAlbedo, uvB).rgb;

    // The same albedo once more at a scale that shares no period with the first read. Only
    // its brightness is used, to vary block against block more and more with distance.
    half3 albedoFar = SAMPLE_TEXTURE2D(_StoneAAlbedo, sampler_StoneAAlbedo, uvA * 0.283 + float2(0.21, 0.47)).rgb;

    albedoA = LabyrinthGrade(albedoA, _StoneACalibration.z, _StoneAColor.rgb, _StoneASaturation);
    albedoB = LabyrinthGrade(albedoB, _StoneBCalibration.z, _StoneBColor.rgb, _StoneBSaturation);

    // Stretches of wall some metres long are built of the second stone. The choice follows
    // the noise and not the wall sections of the mesh, whose straight borders would show as
    // seams; the height makes the second stone creep in along the joints of the first.
    half sectionValue = macro.r * 0.55 + macro.a * 0.45;
    half secondAmount = smoothstep(0.92 - _SecondStoneAmount, 1.08 - _SecondStoneAmount, sectionValue) * step(0.001, _SecondStoneAmount);
    half second = LabyrinthHeightBlend(secondAmount, maskA.b, 0.25);

    half3 stoneAlbedo = lerp(albedoA, albedoB, second);
    half3 normalTS = lerp(normalA, normalB, second);
    half3 stoneMask = lerp(maskA, maskB, second);
    half stoneHeight = stoneMask.b;

    half farBlend = saturate((input.viewDistance - 6.0) / 40.0);
    half farLuma = LabyrinthLuma(albedoFar) / max(_StoneACalibration.z, 0.01);
    stoneAlbedo *= lerp(1.0, farLuma, lerp(0.35, 1.0, farBlend) * _FarVariation);
    stoneAlbedo *= lerp(1.0 - _MacroVariation, 1.0 + _MacroVariation, macro.b * 0.5 + macro.a * 0.5);
    stoneAlbedo *= lerp(half3(1.04, 1.0, 0.95), half3(0.96, 1.0, 1.05), macro.g);

    // ---------------------------------------------------------------------------------
    // Weathering streaks: strands that start at the wall top and die out on the way down,
    // each column with its own length, plus a dirty band right under the top.
    // ---------------------------------------------------------------------------------
    half strand = strands.g * 0.6 + strands.b * 0.4;
    half streakLength = lerp(0.15, 1.0, strands.r * strands.r) * _StreakLength;
    half streakFade = saturate(1.0 - topDepth / streakLength);
    half streakStart = 0.78 - 0.5 * _StreakAmount;
    half streak = smoothstep(streakStart, streakStart + 0.25, strand) * streakFade * streakFade;
    half topBand = exp2(-topDepth * 4.0) * (0.4 + 0.6 * detail.r);
    half grime = pristine ? 0.0 : saturate(streak + topBand * 0.6) * side * step(0.001, _StreakAmount);

    stoneAlbedo *= lerp(half3(1.0, 1.0, 1.0), _StreakColor.rgb, grime);

    // ---------------------------------------------------------------------------------
    // Moss: where it is shaded and damp. At the base, under and on the wall tops, more in
    // closed corridors, in patches given by the low-frequency noise of the mesh.
    // ---------------------------------------------------------------------------------
    half baseTerm = saturate(1.0 - heightAboveGround / _MossBaseHeight);
    baseTerm *= baseTerm;
    half topTerm = saturate(1.0 - topDepth / _MossTopReach);
    topTerm = lerp(1.0, topTerm * topTerm * 0.9, side);
    half patches = mossNoise * 0.6 + macro.g * 0.4;
    // Moss grows in clumps: without them the foot of every wall carries one even green band.
    half clumps = detail.a * 0.6 + macro.a * 0.4;

    half mossPotential = baseTerm * (0.55 + shade * _MossShadeBoost) * smoothstep(0.25, 0.6, patches) * 1.3
        + topTerm * 0.8
        + shade * shade * _MossShadeBoost * 0.8 * smoothstep(0.55, 0.85, patches)
        + grime * shade * 0.25;
    mossPotential *= (0.35 + 1.3 * patches) * (0.55 + 0.9 * clumps) * _MossAmount * lerp(0.85, 1.2, wetness);
    mossPotential = pristine ? 0.0 : saturate(mossPotential);

    // A film stains the stone well before the moss itself closes over it: green where it is
    // damp, a dull brown in a dry land (_StainColor).
    half soot = smoothstep(0.26h, 0.94h, mossNoise * (0.82h + 0.36h * macro.g));
    stoneAlbedo *= lerp(1.0h, _StainColor.a, soot * side);
    half3 stained = stoneAlbedo * _StainColor.rgb;
    stoneAlbedo = lerp(stoneAlbedo, stained, saturate(mossPotential * 1.5) * 0.45);

    // ---------------------------------------------------------------------------------
    // Lichen: pale crusts with crisp edges on the raised parts of the stone, in colonies
    // some metres across, fewer in the dark at the bottom of a corridor and none where
    // water runs down or stands.
    // ---------------------------------------------------------------------------------
    half lichenZone = smoothstep(0.4, 0.8, macro.g * 0.5 + macro.r * 0.5) * lerp(0.8, 1.0, openness);
    half lichenDry = saturate(heightAboveGround / 1.2) * (1.0 - grime);
    half lichenField = detail.a * 0.5 + detail.g * 0.3 + detail.b * 0.2;
    half lichen = pristine ? 0.0 : LabyrinthHeightBlend(_LichenAmount * lichenZone * lichenDry, lichenField, 0.1);
    lichen *= smoothstep(0.15, 0.4, stoneHeight);
    // Grey-white crusts, some colonies with a green cast. A crust is thin: the grain of the
    // stone underneath still shows in it.
    half stoneGrain = LabyrinthLuma(stoneAlbedo) / max(LabyrinthLuma(lerp(_StoneAColor.rgb, _StoneBColor.rgb, second)), 0.01);
    half3 lichenAlbedo = _LichenColor.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.95, 1.0, 0.84), macro.a) * (0.8 + 0.4 * detail.r);
    lichenAlbedo *= lerp(1.0, clamp(stoneGrain, 0.5, 1.5), 0.6);
    stoneAlbedo = lerp(stoneAlbedo, lichenAlbedo, lichen * 0.8);
    half stoneRoughness = lerp(stoneMask.g, 0.95, lichen * 0.8);

    // ---------------------------------------------------------------------------------
    // Moss layer, height-blended: it fills the joints first and closes over the faces last.
    // ---------------------------------------------------------------------------------
    float2 uvMoss = uv / _MossTile;
    half3 mossAlbedo = SAMPLE_TEXTURE2D(_MossAlbedo, sampler_StoneAAlbedo, uvMoss).rgb;
    half3 mossNormal = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D(_MossNormal, sampler_StoneAAlbedo, uvMoss), _MossCalibration.xy, _MossNormalStrength);
    half3 mossMask = SAMPLE_TEXTURE2D(_MossMask, sampler_StoneAAlbedo, uvMoss).rgb;

    // The moss scan is green on its own: its colour is divided out, not only its brightness.
    mossAlbedo = LabyrinthGradeColored(mossAlbedo, _MossAverage.rgb, _MossColor.rgb, _MossSaturation);
    mossAlbedo *= lerp(0.7, 1.3, detail.r);
    mossAlbedo = lerp(mossAlbedo, LabyrinthLuma(mossAlbedo) * half3(1.25, 1.05, 0.55), detail.b * 0.3 * (1.0 - wetness * 0.6));

    half mossThreshold = lerp(stoneHeight, detail.g * 0.5 + detail.b * 0.5, 0.55);
    half moss = pristine ? 0.0 : LabyrinthHeightBlend(mossPotential, mossThreshold, _MossSoftness);

    half3 albedo = lerp(stoneAlbedo, mossAlbedo, moss);
    normalTS = lerp(normalTS, mossNormal, moss);
    half roughness = lerp(stoneRoughness, mossMask.g, moss);
    half occlusion = lerp(stoneMask.r, mossMask.r, moss);
    // The rim of a moss cushion shades the stone next to it.
    occlusion *= 1.0 - 0.35 * saturate(moss * (1.0 - moss) * 4.0);

    // ---------------------------------------------------------------------------------
    // Fire soot and heat bleach (Popielisko only): soot tongues licking up from the
    // ground, a blackened foot, shorter licks higher up where flames once reached
    // through openings, and pale heat-bleached colonies whose joints stay dark and
    // cracked. Outside that land _SootAmount is 0 and none of this runs, so every
    // other land renders exactly as before. No extra texture reads: the streak
    // strands and the macro and detail noise already read above shape it all.
    // ---------------------------------------------------------------------------------
    if (_SootAmount > 0.0h)
    {
        half tongueColumn = strand;
        half tongueLength = lerp(0.5, 3.2, strands.r * strands.r) * (0.7 + 0.5 * macro.a);
        half tongueFade = saturate(1.0 - heightAboveGround / tongueLength);
        half tongues = smoothstep(0.52, 0.82, tongueColumn + (detail.b - 0.5) * 0.22) * tongueFade * tongueFade;
        half footBand = saturate(1.0 - heightAboveGround / (0.55 + 0.35 * detail.r));
        half highLicks = smoothstep(0.62, 0.9, tongueColumn * 0.7 + macro.g * 0.45)
            * smoothstep(1.1, 2.0, heightAboveGround) * saturate(1.0 - (heightAboveGround - 2.0) / 2.4) * 0.55;
        half sootCover = saturate((tongues + footBand * footBand * 0.85 + highLicks) * _SootAmount) * side * (1.0 - moss);
        half grain = 0.65 + 0.7 * detail.r;
        albedo = lerp(albedo, _SootColor.rgb * grain * (0.5 + 0.9 * LabyrinthLuma(albedo)), sootCover * 0.92);
        roughness = lerp(roughness, 0.97, sootCover * 0.7);
        occlusion *= 1.0 - 0.25 * sootCover;

        half bleachZone = smoothstep(0.52, 0.82, macro.r * 0.55 + macro.b * 0.45 + (detail.a - 0.5) * 0.18);
        half bleach = bleachZone * saturate(_SootAmount) * (1.0 - sootCover) * (1.0 - moss) * side;
        half3 bleached = _SootBleachColor.rgb * grain * (0.55 + 0.8 * stoneHeight);
        albedo = lerp(albedo, bleached, bleach * 0.75);
        // The cracks of a bleached patch: its joints and low grain go dark again.
        half cracks = bleach * smoothstep(0.45, 0.12, stoneHeight) * (0.5 + 0.6 * detail.g);
        albedo = lerp(albedo, _SootColor.rgb * 1.6, saturate(cracks) * 0.7);
        roughness = lerp(roughness, 0.95, bleach * 0.5);
    }

    // ---------------------------------------------------------------------------------
    // Water: a damp base with a ragged upper edge, a film everywhere once it rains, more in
    // the streaks, on the tops and in the joints.
    // ---------------------------------------------------------------------------------
    half soak = smoothstep(0.25, 1.0, wetness);
    half damp = saturate(1.0 - heightAboveGround / (_WetBaseHeight * (0.55 + 0.9 * detail.r)));
    damp = damp * damp * saturate(wetness * 2.5);
    half wet = soak * 0.85 + damp + grime * wetness * 0.6 + shade * wetness * 0.25 + (1.0 - side) * wetness * 0.4;

    // Tide line: where the water of a marsh stood higher once, the lowest band of the wall
    // is stained dark olive with algae and stays wet. Its top edge is ragged, highest in the
    // joints, and a darker, slimier strip lies right above the ground.
    UNITY_BRANCH
    if (_TideHeight > 0.001)
    {
        half tideTop = _TideHeight * (0.7 + 0.45 * detail.r + 0.25 * (macro.b - 0.5)) + (1.0 - stoneHeight) * 0.12;
        half tide = saturate((tideTop - heightAboveGround) / 0.12) * side;
        half slime = saturate(1.0 - heightAboveGround / (0.25 + 0.2 * detail.g)) * side;
        half3 band = _TideColor.rgb * lerp(0.85, 1.1, detail.b) * lerp(1.0, 0.7, slime);
        albedo = lerp(albedo, albedo * band, tide * (1.0 - 0.5 * moss));
        wet = max(wet, tide * (0.75 + 0.25 * slime));
    }

    wet = saturate(wet * (1.25 - 0.5 * stoneHeight));
    // A lichen crust takes up little water and stays pale.
    wet *= 1.0 - 0.6 * lichen * (1.0 - moss);

    half smoothness = 1.0 - roughness;
    LabyrinthApplyWetness(albedo, smoothness, normalTS, wet, lerp(_WetDarkening, 0.8, moss), lerp(_WetSmoothness, 0.45, moss), 0.3);

    // The foot of a wall never sees much sky.
    half footOcclusion = lerp(0.8, 1.0, saturate(heightAboveGround * 2.0 + (1.0 - side)));

    // The veins of Glebia glow out of the stone itself (emission only, never a light).
    // Outside that land _VeinIntensity is 0 and the map is not even read, so every other
    // land renders exactly as before. Veins do not grow on moss.
    half3 emission = half3(0.0, 0.0, 0.0);
    if (_VeinIntensity > 0.0h)
    {
        // Two reads of the one map, the second rotated and at a period that shares
        // nothing with the first, so the branching never repeats visibly at one
        // scale (gpt2's report); the macro noise then gates whole stretches bare,
        // so veins come in rare groups with gaps of plain black stone between.
        half3 veinA = SAMPLE_TEXTURE2D(_VeinEmissive, sampler_StoneAAlbedo, uv / _VeinTile).rgb;
        float2 uvVeinB = float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80) / (_VeinTile * 2.63) + float2(0.37, 0.71);
        half3 veinB = SAMPLE_TEXTURE2D(_VeinEmissive, sampler_StoneAAlbedo, uvVeinB).rgb;
        half gate = smoothstep(0.38, 0.78, macro.g * 0.55 + macro.a * 0.45);
        half3 vein = max(veinA, veinB * 0.8h) * (0.12h + 0.88h * gate);
        emission = vein * _VeinColor.rgb * (_VeinIntensity * LabyrinthVeinPulse()) * (1.0h - moss);
    }

    LabyrinthSurfaceOutput output;
    output.albedo = albedo;
    output.normalTS = normalTS;
    output.smoothness = smoothness;
    output.occlusion = lerp(1.0, occlusion, _OcclusionStrength) * footOcclusion;
    output.skyOcclusion = lerp(_SkyOcclusionFloor, 1.0, openness);
    output.tangentWS = projection.tangentWS;
    output.bitangentWS = projection.bitangentWS;
    output.emission = emission;
    return output;
}

#endif
