#ifndef LABYRINTH_GROUND_SURFACE_INCLUDED
#define LABYRINTH_GROUND_SURFACE_INCLUDED

// Surface of Labyrinth/Ground. 14 texture reads per pixel:
//   2 noise (macro, detail) and 3 for each of the four layers (albedo, normal, mask).
// No read depends on another one and there are no loops.

// Noise scales in metres per tile of the 4-channel noise map. Its channels hold patterns
// of 1/3, 1/8, 1/24 and 1/6 of a tile (r, g, b, a), each spread evenly over 0..1.
#define GROUND_MACRO_TILE 31.0
#define GROUND_DETAIL_TILE 4.3

struct GroundLayer
{
    half3 albedo;
    half3 normalTS;
    half occlusion;
    half roughness;
    half height;
};

#define SAMPLE_GROUND_LAYER(layer, name, uvLayer) \
    layer.albedo = LabyrinthGrade(SAMPLE_TEXTURE2D(_##name##Albedo, sampler_CobbleAlbedo, uvLayer).rgb, _##name##Calibration.z, _##name##Color.rgb, _##name##Saturation); \
    layer.normalTS = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D(_##name##Normal, sampler_CobbleAlbedo, uvLayer), _##name##Calibration.xy, _NormalStrength); \
    { \
        half3 layerMask = SAMPLE_TEXTURE2D(_##name##Mask, sampler_CobbleAlbedo, uvLayer).rgb; \
        layer.occlusion = layerMask.r; \
        layer.roughness = layerMask.g; \
        layer.height = layerMask.b; \
    }

void BlendGroundLayer(inout GroundLayer base, GroundLayer top, half weight)
{
    base.albedo = lerp(base.albedo, top.albedo, weight);
    base.normalTS = lerp(base.normalTS, top.normalTS, weight);
    base.occlusion = lerp(base.occlusion, top.occlusion, weight);
    base.roughness = lerp(base.roughness, top.roughness, weight);
    base.height = lerp(base.height, top.height, weight);
}

LabyrinthSurfaceOutput LabyrinthEvaluateSurface(LabyrinthSurfaceInput input)
{
    LabyrinthProjection projection = LabyrinthProject(input.positionWS, input.normalWS);
    float2 uv = projection.uv;

    half openness = input.color.r;
    half patchNoise = input.color.b;
    half clearance = input.color.a;
    half nearWall = 1.0 - clearance;
    half shade = 1.0 - openness;
    half wetness = saturate(_LabyrinthWetness);

    half4 macro = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / GROUND_MACRO_TILE);
    half4 detail = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / GROUND_DETAIL_TILE + float2(0.53, 0.19));

    GroundLayer cobble;
    GroundLayer dirt;
    GroundLayer mud;
    GroundLayer leaves;
    SAMPLE_GROUND_LAYER(cobble, Cobble, uv / _CobbleTile)
    SAMPLE_GROUND_LAYER(dirt, Dirt, uv / _DirtTile + float2(0.27, 0.63))
    SAMPLE_GROUND_LAYER(mud, Mud, uv / _MudTile + float2(0.71, 0.11))
    SAMPLE_GROUND_LAYER(leaves, Leaves, uv / _LeavesTile + float2(0.43, 0.87))

    // Where each layer sits in the common relief: cobbles stand proud, dirt lies between
    // them, mud is the bottom of the hollows.
    half cobbleJoint = 1.0 - cobble.height;
    cobble.height = 0.35 + 0.65 * cobble.height;
    dirt.height = 0.25 + 0.40 * dirt.height;
    mud.height = 0.08 + 0.30 * mud.height;

    // The slow rise and fall of the ground, 0 = bottom of a hollow.
    half terrain = macro.g * 0.75 + macro.b * 0.25;

    // ---------------------------------------------------------------------------------
    // Packed dirt: in patches, more of it in the open chambers. It buries the joints first
    // and the crowns of the cobbles last.
    // ---------------------------------------------------------------------------------
    half dirtAmount = saturate(_DirtAmount + (patchNoise - 0.5) * 1.1 + (macro.r - 0.5) * 0.7
        + (openness - 0.5) * _DirtInOpen + nearWall * 0.15) * step(0.001, _DirtAmount);
    half dirtWeight = LabyrinthHeightBlend(dirtAmount, cobble.height * 0.8 + detail.b * 0.2, 0.25);

    GroundLayer ground = cobble;
    BlendGroundLayer(ground, dirt, dirtWeight);

    // ---------------------------------------------------------------------------------
    // Mud: in the hollows of the terrain, where the puddles will stand.
    // ---------------------------------------------------------------------------------
    half mudAmount = saturate((_MudAmount - terrain) * 4.0 + 0.5 + (shade - 0.5) * 0.2 + (wetness - 0.5) * 0.2) * step(0.001, _MudAmount);
    half mudWeight = LabyrinthHeightBlend(mudAmount, ground.height, 0.3);
    BlendGroundLayer(ground, mud, mudWeight);

    // ---------------------------------------------------------------------------------
    // Moss in the cobble joints, near the walls and in the shade. Colour only.
    // ---------------------------------------------------------------------------------
    half cobbleWeight = (1.0 - dirtWeight) * (1.0 - mudWeight);
    half jointMoss = smoothstep(0.45, 0.8, cobbleJoint) * cobbleWeight
        * saturate(nearWall * 0.8 + shade * 0.5 + (patchNoise - 0.5) * 0.8) * _JointMoss;
    ground.albedo = lerp(ground.albedo, _JointMossColor.rgb * (0.6 + 0.8 * detail.b), jointMoss);
    ground.roughness = lerp(ground.roughness, 0.9, jointMoss);

    // ---------------------------------------------------------------------------------
    // Leaf litter: blown against the walls, a few elsewhere. Single leaves show first.
    // ---------------------------------------------------------------------------------
    // The wind leaves them in drifts along some stretches of wall and sweeps others bare.
    half drifts = smoothstep(0.3, 0.7, patchNoise * 0.5 + macro.a * 0.5);
    half leafAmount = saturate(nearWall * nearWall * _LeavesAtWalls * (0.4 + 1.2 * detail.a) * drifts
        + _LeavesScatter * smoothstep(0.45, 0.9, macro.a) * (0.5 + detail.r));
    half leafWeight = LabyrinthHeightBlend(leafAmount, lerp(1.0 - leaves.height, detail.g, 0.4), 0.2);
    leaves.height = ground.height + 0.1 * leaves.height;
    BlendGroundLayer(ground, leaves, leafWeight);

    ground.albedo *= lerp(1.0 - _MacroVariation, 1.0 + _MacroVariation, macro.r);

    // ---------------------------------------------------------------------------------
    // Water. The level rises with the wetness; whatever lies below it is a puddle: flat,
    // dark and glossy. Just above the waterline the ground is soaked.
    // ---------------------------------------------------------------------------------
    half relief = terrain * 0.7 + ground.height * 0.3;
    half depth = wetness * _PuddleLevel - relief;
    half puddle = smoothstep(0.0, 0.03, depth);
    half deep = saturate(depth / 0.12);

    half soak = smoothstep(0.25, 1.0, wetness);
    half shore = smoothstep(-0.10, 0.0, depth);
    half wet = saturate(soak * (1.5 - 0.9 * terrain) + shore + shade * wetness * 0.3 + nearWall * wetness * 0.2);

    half wetSmoothness = lerp(_WetSmoothness.x, _WetSmoothness.y, dirtWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.z, mudWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.w, leafWeight);

    half3 albedo = ground.albedo;
    half3 normalTS = ground.normalTS;
    half smoothness = 1.0 - ground.roughness;
    half gloss = LabyrinthApplyWetness(albedo, smoothness, normalTS, wet, _WetDarkening, wetSmoothness, 0.15);

    albedo = lerp(albedo, _PuddleColor.rgb, puddle * lerp(0.4, 0.92, deep));
    normalTS = lerp(normalTS, half3(0.0, 0.0, 1.0), puddle * lerp(0.85, 1.0, deep));
    smoothness = lerp(smoothness, _PuddleSmoothness, puddle);

    half occlusion = lerp(1.0, ground.occlusion, _OcclusionStrength);
    occlusion *= lerp(_EdgeOcclusion, 1.0, saturate(clearance * 5.0));
    occlusion = lerp(occlusion, 1.0, puddle);

    // Water mirrors the sky even at the bottom of a corridor, where little of it lights the
    // stone: a puddle fully, a wet film in part.
    half skyOcclusion = lerp(_SkyOcclusionFloor, 1.0, openness);
    skyOcclusion = lerp(skyOcclusion, max(skyOcclusion, 0.85), max(puddle, gloss * 0.6));

    LabyrinthSurfaceOutput output;
    output.albedo = albedo;
    output.normalTS = normalTS;
    output.smoothness = smoothness;
    output.occlusion = occlusion;
    output.skyOcclusion = skyOcclusion;
    output.tangentWS = projection.tangentWS;
    output.bitangentWS = projection.bitangentWS;
    return output;
}

#endif
