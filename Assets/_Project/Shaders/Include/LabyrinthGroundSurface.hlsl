#ifndef LABYRINTH_GROUND_SURFACE_INCLUDED
#define LABYRINTH_GROUND_SURFACE_INCLUDED

float4 _PristineRoom;

// Surface of Labyrinth/Ground. At most 17 texture reads per pixel: 2 noise (macro, detail)
// and 3 for each of the five layers (albedo, normal, mask). Slabs and cobbles are read in
// branches, so only the doorways between corridor and chamber read both: elsewhere 14.
// In Glebia only, one more read: the vein emissive map (skipped where intensity is 0).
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

// The same with explicit derivatives, for reads inside a branch.
#define SAMPLE_GROUND_LAYER_GRAD(layer, name, uvLayer, dx, dy) \
    layer.albedo = LabyrinthGrade(SAMPLE_TEXTURE2D_GRAD(_##name##Albedo, sampler_CobbleAlbedo, uvLayer, dx, dy).rgb, _##name##Calibration.z, _##name##Color.rgb, _##name##Saturation); \
    layer.normalTS = LabyrinthUnpackNormal(SAMPLE_TEXTURE2D_GRAD(_##name##Normal, sampler_CobbleAlbedo, uvLayer, dx, dy), _##name##Calibration.xy, _NormalStrength); \
    { \
        half3 layerMask = SAMPLE_TEXTURE2D_GRAD(_##name##Mask, sampler_CobbleAlbedo, uvLayer, dx, dy).rgb; \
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
    half chamber = input.color.g;
    half patchNoise = input.color.b;
    half clearance = input.color.a;
    half nearWall = 1.0 - clearance;
    half shade = 1.0 - openness;
    float2 roomDelta = abs(TransformWorldToObject(input.positionWS).xz - _PristineRoom.xy);
    bool pristine = all(roomDelta < _PristineRoom.zw);
    half wetness = pristine ? 0.0 : saturate(_LabyrinthWetness);

    half4 macro = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / GROUND_MACRO_TILE);
    half4 detail = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv / GROUND_DETAIL_TILE + float2(0.53, 0.19));

    // How far the cobbles of a chamber have taken over the slabs of the corridors, 0..1.
    // The noise pushes the edge back and forth by a metre or two, so no doorway gets a
    // straight line. See the paving below.
    half cobbleAmount = pristine ? 1.0 : saturate((chamber - 0.5) * 2.2 + 0.5 + (macro.a - 0.5) * _ChamberEdge + (detail.r - 0.5) * _ChamberEdge * 0.5);

    // Each floor is read only where it can show: away from the doorways a pixel reads 14
    // textures, at a doorway 17. The derivatives are taken outside the branches.
    float2 uvSlab = uv / _SlabTile + float2(0.17, 0.41);
    float2 uvCobble = uv / _CobbleTile;
    float2 uvDx = ddx(uv);
    float2 uvDy = ddy(uv);
    GroundLayer slab = (GroundLayer)0;
    GroundLayer cobble = (GroundLayer)0;
    UNITY_BRANCH
    if (cobbleAmount < 1.0)
    {
        SAMPLE_GROUND_LAYER_GRAD(slab, Slab, uvSlab, uvDx / _SlabTile, uvDy / _SlabTile)
    }

    UNITY_BRANCH
    if (cobbleAmount > 0.0)
    {
        SAMPLE_GROUND_LAYER_GRAD(cobble, Cobble, uvCobble, uvDx / _CobbleTile, uvDy / _CobbleTile)
    }

    GroundLayer dirt;
    GroundLayer mud;
    GroundLayer leaves;
    SAMPLE_GROUND_LAYER(dirt, Dirt, uv / _DirtTile + float2(0.27, 0.63))
    SAMPLE_GROUND_LAYER(mud, Mud, uv / _MudTile + float2(0.71, 0.11))
    SAMPLE_GROUND_LAYER(leaves, Leaves, uv / _LeavesTile + float2(0.43, 0.87))

    // Where each layer sits in the common relief: slabs and cobbles stand proud, dirt lies
    // between them, mud is the bottom of the hollows.
    half slabJoint = 1.0 - slab.height;
    half cobbleJoint = 1.0 - cobble.height;
    slab.height = 0.35 + 0.65 * slab.height;
    cobble.height = 0.35 + 0.65 * cobble.height;
    dirt.height = 0.25 + 0.40 * dirt.height;
    mud.height = 0.08 + 0.30 * mud.height;

    // The slow rise and fall of the ground, 0 = bottom of a hollow.
    half terrain = macro.g * 0.75 + macro.b * 0.25;

    // ---------------------------------------------------------------------------------
    // Paving: slabs in the corridors, cobbles in the chambers. Toward a chamber the cobbles
    // fill the slab joints and worn hollows first and close over the slabs last. At amount
    // 0 the weight is exactly 0 and at amount 1 exactly 1, so the floor that was not read
    // never shows.
    // ---------------------------------------------------------------------------------
    half cobbleWeight = LabyrinthHeightBlend(cobbleAmount, slab.height * 0.7 + detail.g * 0.3, 0.2);

    GroundLayer ground = slab;
    BlendGroundLayer(ground, cobble, cobbleWeight);
    half paveJoint = lerp(slabJoint, cobbleJoint, cobbleWeight);

    // ---------------------------------------------------------------------------------
    // Soil: where grass grows the paving has gone under dark, wet earth. It is made of the
    // mud and the stony dirt read above, so it costs no texture read. It fills the joints
    // first and never quite closes over the tallest stones; its edge wanders with the noise,
    // and where the weight is zero nothing of it shows.
    // ---------------------------------------------------------------------------------
    half soil = input.extra.x;
    // The noise only works on the edge of a patch: none where there is no soil, little
    // where the soil is whole.
    half soilEdge = (4.0 * soil * (1.0 - soil) + 0.1 * saturate(soil * 4.0)) * _SoilEdge;
    half soilAmount = saturate(soil * _SoilCover + ((macro.a - 0.5) * 0.9 + (detail.r - 0.5) * 0.6) * soilEdge);
    soilAmount = min(soilAmount, _SoilCover);
    half soilWeight = LabyrinthHeightBlend(soilAmount, ground.height * 0.75 + detail.g * 0.25, 0.22);

    GroundLayer earth = mud;
    BlendGroundLayer(earth, dirt, smoothstep(0.42, 0.68, detail.b * 0.6 + macro.b * 0.4) * 0.7);
    half soilMoss = smoothstep(0.45, 0.75, macro.g * 0.5 + detail.a * 0.5) * _SoilMoss;
    earth.albedo = lerp(earth.albedo * _SoilColor.rgb, _JointMossColor.rgb * (0.5 + 0.7 * detail.b), soilMoss);
    earth.height = 0.3 + 0.3 * earth.height;
    BlendGroundLayer(ground, earth, soilWeight);
    paveJoint *= 1.0 - soilWeight;

    // ---------------------------------------------------------------------------------
    // Packed dirt: in patches, more of it in the open chambers. It buries the joints first
    // and the crowns of the stones last.
    // ---------------------------------------------------------------------------------
    half dirtAmount = saturate(_DirtAmount + (patchNoise - 0.5) * 1.1 + (macro.r - 0.5) * 0.7
        + (openness - 0.5) * _DirtInOpen + nearWall * 0.15) * step(0.001, _DirtAmount);
    half dirtWeight = LabyrinthHeightBlend(dirtAmount, ground.height * 0.8 + detail.b * 0.2, 0.25) * (1.0 - soilWeight);

    BlendGroundLayer(ground, dirt, dirtWeight);

    // ---------------------------------------------------------------------------------
    // Mud: in the hollows of the terrain, where the puddles will stand.
    // ---------------------------------------------------------------------------------
    // The ground only lies below zero in the basin of a cistern: its steps and bottom stand
    // in water, so they are soaked, silted and green with algae.
    half sunk = saturate(-input.positionWS.y * 8.0 - 0.2);
    half silt = saturate(-input.positionWS.y * 4.0 - 1.4) * 0.5;

    half mudAmount = saturate((_MudAmount - terrain) * 4.0 + 0.5 + (shade - 0.5) * 0.2 + (wetness - 0.5) * 0.2 + silt) * step(0.001, _MudAmount);
    half mudWeight = LabyrinthHeightBlend(mudAmount, ground.height, 0.3) * (1.0 - soilWeight);
    BlendGroundLayer(ground, mud, mudWeight);

    // ---------------------------------------------------------------------------------
    // Standing water of a land: around the waterline the water leaves stones, twigs and
    // reed litter (the dirt layer) in a ragged band, from a hand below the surface to a
    // little above it; the band wanders with the noise so the shore is never a clean line.
    // ---------------------------------------------------------------------------------
    half hasWaterLine = step(-1.0, _WaterLine);
    half aboveWater = input.positionWS.y - _WaterLine;
    half shoreZone = saturate(1.0 - abs(aboveWater + 0.03 + (detail.a - 0.5) * 0.08) / 0.11) * hasWaterLine;
    half shoreAmount = saturate(shoreZone * _ShoreStones * 1.3 + (detail.b - 0.5) * 0.6 + (macro.r - 0.5) * 0.3 - 0.15) * step(0.001, shoreZone);
    half shoreWeight = LabyrinthHeightBlend(shoreAmount, dirt.height * 0.6 + detail.g * 0.4, 0.2);
    BlendGroundLayer(ground, dirt, shoreWeight);
    dirtWeight = max(dirtWeight, shoreWeight);

    // ---------------------------------------------------------------------------------
    // Moss in the joints of the paving, near the walls and in the shade. Colour only.
    // ---------------------------------------------------------------------------------
    half paveWeight = (1.0 - dirtWeight) * (1.0 - mudWeight);
    half jointMoss = smoothstep(0.45, 0.8, paveJoint) * paveWeight
        * saturate(nearWall * 0.8 + shade * 0.5 + (patchNoise - 0.5) * 0.8) * _JointMoss;
    ground.albedo = lerp(ground.albedo, _JointMossColor.rgb * (0.6 + 0.8 * detail.b), jointMoss);
    ground.roughness = lerp(ground.roughness, 0.9, jointMoss);

    // ---------------------------------------------------------------------------------
    // Leaf litter: blown against the walls, a few elsewhere. Single leaves show first.
    // ---------------------------------------------------------------------------------
    // The wind leaves them in drifts along some stretches of wall and sweeps others bare.
    half drifts = smoothstep(0.3, 0.7, patchNoise * 0.5 + macro.a * 0.5);
    half leafAmount = saturate(nearWall * nearWall * _LeavesAtWalls * (0.4 + 1.2 * detail.a) * drifts
        + _LeavesScatter * smoothstep(0.45, 0.9, macro.a) * (0.5 + detail.r)
        + soilWeight * _SoilLeaves * smoothstep(0.3, 0.75, detail.a * 0.6 + macro.r * 0.4));

    // A forest land: a carpet of litter over the whole floor, deepest at the wall foot and in
    // the corners, thinning toward the middle of a corridor, where the paving breaks through
    // in patches the noise shapes (the height blend below makes their edges ragged).
    half carpet = _LeavesCover * saturate(0.5 + nearWall * 0.8 + (macro.a - 0.5) * 1.1
        + (detail.r - 0.5) * 0.8 + (patchNoise - 0.5) * 0.7 - cobbleWeight * 0.1);
    leafAmount = saturate(leafAmount + carpet);
    half leafWeight = LabyrinthHeightBlend(leafAmount, lerp(1.0 - leaves.height, detail.g, 0.4), 0.2);
    leaves.height = ground.height + 0.1 * leaves.height;
    BlendGroundLayer(ground, leaves, leafWeight);

    if (pristine) ground = cobble;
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
    // Soaked just above the waterline of standing water, darkest at the line.
    half waterBand = pristine ? 0.0 : (1.0 - smoothstep(0.0, _WaterLineBand, aboveWater)) * hasWaterLine;
    half wet = saturate(soak * (1.5 - 0.9 * terrain) + shore + shade * wetness * 0.3 + nearWall * wetness * 0.2 + sunk + waterBand);

    half wetSmoothness = lerp(_SlabWetSmoothness, _WetSmoothness.x, cobbleWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.y, dirtWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.z, mudWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.y, soilWeight);
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.w, leafWeight);
    // The mud at the waterline is slick.
    wetSmoothness = lerp(wetSmoothness, _WetSmoothness.z, waterBand * (1.0 - shoreWeight * 0.5));

    half3 albedo = lerp(ground.albedo, ground.albedo * _BasinTint.rgb, sunk);
    half3 normalTS = ground.normalTS;
    half smoothness = 1.0 - ground.roughness;
    half gloss = LabyrinthApplyWetness(albedo, smoothness, normalTS, wet, _WetDarkening, wetSmoothness, 0.15);
    albedo *= 1.0 - 0.25 * waterBand * (1.0 - smoothstep(0.0, _WaterLineBand * 0.5, aboveWater));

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

    // The veins of Glebia run through the paving too (emission only, never a light).
    // Outside that land _VeinIntensity is 0 and the map is not even read, so every other
    // land renders exactly as before. A puddle drowns the glow.
    half3 emission = half3(0.0, 0.0, 0.0);
    if (_VeinIntensity > 0.0h)
    {
        // As on the walls: a rotated second read breaks the tile's repetition and
        // the macro noise leaves whole stretches of paving bare.
        half3 veinA = SAMPLE_TEXTURE2D(_VeinEmissive, sampler_CobbleAlbedo, uv / _VeinTile).rgb;
        float2 uvVeinB = float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80) / (_VeinTile * 2.63) + float2(0.37, 0.71);
        half3 veinB = SAMPLE_TEXTURE2D(_VeinEmissive, sampler_CobbleAlbedo, uvVeinB).rgb;
        half gate = smoothstep(0.38, 0.78, macro.g * 0.55 + macro.a * 0.45);
        half3 vein = max(veinA, veinB * 0.8h) * (0.12h + 0.88h * gate);
        emission = vein * _VeinColor.rgb * (_VeinIntensity * LabyrinthVeinPulse()) * (1.0h - puddle);
    }

    LabyrinthSurfaceOutput output;
    output.albedo = albedo;
    output.normalTS = normalTS;
    output.smoothness = smoothness;
    output.occlusion = occlusion;
    output.skyOcclusion = skyOcclusion;
    output.tangentWS = projection.tangentWS;
    output.bitangentWS = projection.bitangentWS;
    output.emission = emission;
    return output;
}

#endif
