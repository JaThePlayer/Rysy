local autotiler = {}

function autotiler.checkTile(value, target, ignore, air, wildcard)
    if ignore then
        return not (target == air or ignore[target] or (ignore[wildcard] and value ~= target))
    end

    return target ~= air
end

function autotiler.getQuads(x, y, tiles, meta, airTile, emptyTile, wildcard, defaultQuad, defaultSprite, checkTile)
    -- TODO: reverse-engineer returned format and try to get this working via C#, auspicioushelper uses this! 
    _RYSY_unimplemented()
end

function autotiler.getQuadsWithBitmask(x, y, tiles, meta, airTile, emptyTile, wildcard, defaultQuad, defaultSprite, checkTile, lshift, bxor, band)
    _RYSY_unimplemented()
end

function autotiler.loadTilesetXML(filename)
    _RYSY_unimplemented()
end

return autotiler