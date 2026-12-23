local celesteRender = require("celeste_render")
local utils = require("utils")

local brushHelper = {}

-- Returns true if a placement happened, false otherwise
-- A placement doesn't happen if the tile is the same as the brush, it is out of bounds or it is " "
-- This version does not update the drawing, only set the data
-- In the material, "0" is considered the tile air, while " " is considered "no change"
function brushHelper.placeTileRaw(room, x, y, material, layer)
    local tilesMatrix = room[layer].matrix
    local materialType = utils.typeof(material)

    if materialType == "matrix" then
        local res = false
        local materialWidth, materialHeight = material:size()

        for i = 1, materialWidth do
            for j = 1, materialHeight do
                local tx, ty = x + i - 1, y + j - 1
                local target = tilesMatrix:get(tx, ty, "0")
                local mat = material:getInbounds(i, j)

                if mat ~= target and mat ~= " " then
                    tilesMatrix:set(tx, ty, mat)

                    res = res or tilesMatrix:inbounds(tx, ty)
                end
            end
        end

        return res

    else
        local target = tilesMatrix:get(x, y, "0")

        if target ~= material and material ~= " " then
            tilesMatrix:set(x, y, material)

            return tilesMatrix:inbounds(x, y)
        end
    end
end

-- Has some duplication from celesteRender getTilesBatch for performance reasons
-- needsUpdate set up as {x1, y1, x2, y2, ..., xn, yn} for performance reasons, less table creation than {{x1, y1}, ...}
-- In the material, "0" is considered the tile air, while " " is considered "no change"
-- Does not use placeTilesRaw for performance reasons, and because we explicitly need to track what changed
function brushHelper.updateRender(room, x, y, material, layer, randomMatrix)
    _RYSY_unimplemented()
end

function brushHelper.placeTile(room, x, y, material, layer)
    _RYSY_unimplemented()
end

function brushHelper.getTile(room, x, y, layer)
    local tilesMatrix = room[layer].matrix

    return tilesMatrix:get(x, y, "0")
end

function brushHelper.getTilerMeta(layer)
    local tilerMeta = layer == "tilesFg" and celesteRender.tilesMetaFg or celesteRender.tilesMetaBg

    return tilerMeta
end

function brushHelper.getValidTiles(layer, addAir)
    local tilerMeta = brushHelper.getTilerMeta(layer)
    local paths = {}

    for id, tileset in pairs(tilerMeta) do
        paths[id] = tileset.path
    end

    if addAir ~= false then
        paths["0"] = "Air"
    end

    return paths
end

function brushHelper.cleanMaterialPath(path, layer, displayName)
    if displayName then
        return displayName
    end

    -- Remove path and humanize just the filename

    path = utils.filename(utils.convertToUnixPath(path), "/") or path

    if layer == "tilesBg" then
        path = path:match("^bg(.*)") or path
    end

    return utils.humanizeVariableName(path)
end

function brushHelper.getMaterialLookup(layer, addAir)
    local lookup = {}
    local tilesets = brushHelper.getTilerMeta(layer)

    for id, tileset in pairs(tilesets) do
        local cleanPath = brushHelper.cleanMaterialPath(tileset.path, layer, tileset.displayName)

        lookup[cleanPath] = id
    end

    if addAir ~= false then
        lookup["Air"] = "0"
    end

    return lookup
end

return brushHelper