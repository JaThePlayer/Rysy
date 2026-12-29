using Rysy.Helpers;
using Rysy.Layers;
using Rysy.LuaSupport;
using Rysy.Selections;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Rysy.Graphics;

public class Tilegrid : ILuaWrapper {
    public int TileSizeInPixels { get; set; } = 8;
    
    public Tilegrid() { }

    public Tilegrid(char[,] tiles, int tileSizeInPixels = 8) {
        Tiles = tiles;
        TileSizeInPixels = tileSizeInPixels;
    }

    public Tilegrid(int widthPixels, int heightPixels, int tileSizeInPixels = 8) {
        TileSizeInPixels = tileSizeInPixels;
        Tiles = new char[widthPixels / tileSizeInPixels, heightPixels / tileSizeInPixels];
        Tiles.Fill('0');
    }

    /// <summary>
    /// (In tiles)
    /// </summary>
    public int Width { get; private set; }

    /// <summary>
    /// (In tiles)
    /// </summary>
    public int Height { get; private set; }
    
    public char[,] Tiles {
        get;
        set {
            field = value;
            Width = value.GetLength(0);
            Height = value.GetLength(1);
            MarkEdited();
            CachedSprites = null;
        }
    } = null!;

    public int? Depth { get; set; }

    public Autotiler? Autotiler {
        get;
        set {
            if (field == value)
                return;
            field = value;

            // Make sure to clear the render cache whenever the autotiler data changes
            field!.TilesetDataCacheToken.OnInvalidate += MarkEdited;

            MarkEdited();
        }
    }

    /// <summary>
    /// A token which will be invalidated when the render cache needs to be cleared, for example when tiles are edited, or the Autotiler used is changed.
    /// The object that assigns this token is responsible for resetting the token once the render cache is reestablished.
    /// </summary>
    public CacheToken? RenderCacheToken { get; set; }

    private void MarkEdited() {
        _cachedElement = null;
        RenderCacheToken?.Invalidate();
        CachedSprites = null;
    }

    public char SafeTileAt(int x, int y) {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return '0';

        return Tiles[x, y];
    }

    public char SafeTileAt(int x, int y, char def) {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
            return def;

        return Tiles[x, y];
    }

    /// <summary>
    /// Safely sets a tile at (x,y). If this caused a change, returns true, false otherwise.
    /// </summary>
    public bool SafeSetTile(char tile, int x, int y) {
        return SafeReplaceTile(tile, x, y, out _);
    }

    /// <summary>
    /// Safely sets a tile at (x,y). If this caused a change, returns true, false otherwise. Sets the previous tile at this location to <paramref name="oldTile"/>
    /// </summary>
    public bool SafeReplaceTile(char tile, int x, int y, out char oldTile) {
        if (x < 0 || y < 0 || x >= Width || y >= Height) {
            oldTile = '0';
            return false;
        }

        ref var currentTile = ref Tiles[x, y];
        oldTile = currentTile;
        if (currentTile == tile)
            return false;
        currentTile = tile;
        MarkEdited();
        if (CachedSprites is { } cached) {
            Autotiler!.UpdateSpriteList(cached, Tiles, x, y, true);
        }
        return true;
    }

    /// <summary>
    /// Replaces all provided tiles by <paramref name="tile"/> at once. More optimal than calling any other SetTile methods for larger areas.
    /// </summary>
    /// <param name="tile">The tile id to replace with</param>
    /// <param name="locations">A enumerator returning all locations to change. Might be evaluated more than once!!!</param>
    /// <param name="delta">Stores all changes done by this operation, can be used to undo.</param>
    /// <param name="locationCountHint">A hint for how many elements will get returned by <paramref name="locations"/>, to help create a well-suited buffer.</param>
    /// <typeparam name="T">The type of the <paramref name="locations"/> enumerator.</typeparam>
    /// <returns>Whether any tiles got edited.</returns>
    public bool BulkReplaceTiles<T>(char tile, T locations, out BulkReplaceDelta delta, int? locationCountHint = null) where T : IEnumerator<Point> {
        var tiles = Tiles;
        bool anyChanged = false;

        List<char> oldTiles = locationCountHint is { } hint ? new(hint) : new();
        delta = new(oldTiles);

        while (locations.MoveNext()) {
            (int x, int y) = locations.Current;
            var changed = tiles.TryReplace(x, y, tile, out var last);
            anyChanged |= changed;
            oldTiles.Add(changed ? last : tile);
        }
        oldTiles.TrimExcess();
        locations.Reset();

        if (!anyChanged)
            return false;
        
        if (CachedSprites is { } cached) {
            Autotiler!.BulkUpdateSpriteList(cached, Tiles, locations, true);
        }
        MarkEdited();

        return true;
    }

    /// <summary>
    /// Replaces all provided tiles by <paramref name="locations"/> at once. More optimal than calling any other SetTile methods for larger areas.
    /// </summary>
    /// <param name="tile">The tile id to replace with</param>
    /// <param name="locations">A bit array holding the locations of changed tiles. Values set to true will be replaced, others ignored. The length of this array should be equal to the length of the tilegrid.</param>
    /// <param name="delta">Stores all changes done by this operation, can be used to undo.</param>
    /// <param name="locationCountHint">A hint for how many locations will be changed, to help create a well-suited buffer.</param>
    /// <returns>Whether any tiles got edited.</returns>
    internal bool BulkReplaceTiles(char tile, BitArray locations, out BulkReplaceDelta delta, int? locationCountHint = null)
    => BulkReplaceTiles(tile, locations.EnumerateTrue2dLocations(Tiles.GetLength(0)).GetEnumerator(), out delta, locationCountHint);
    
    /// <summary>
    /// Replaces all tiles at locations indicated by <paramref name="locations"/> with tiles from the corresponding index from <paramref name="delta"/>
    /// </summary>
    internal bool BulkReplaceTiles<T>(T locations, BulkReplaceDelta delta) where T : IEnumerator<Point> {
        if (delta.OldTiles is not { } oldTiles) {
            throw new InvalidOperationException($"The provided delta has been cleared already.");
        }
        
        var tiles = Tiles;
        bool anyChanged = false;

        var i = 0;
        while (locations.MoveNext()) {
            var (x, y) = locations.Current;
            anyChanged |= tiles.TrySet(x, y, oldTiles[i++]);
        }
        locations.Reset();

        if (anyChanged) {
            if (CachedSprites is { } cached) {
                Autotiler!.BulkUpdateSpriteList(cached, Tiles, locations, true);
            }
            MarkEdited();
        }
        
        return anyChanged;
    }
    
    internal bool BulkReplaceTiles(BitArray locations, BulkReplaceDelta delta)
        => BulkReplaceTiles(locations.EnumerateTrue2dLocations(Tiles.GetLength(0)).GetEnumerator(), delta);

    public sealed class BulkReplaceDelta {
        internal List<char>? OldTiles { get; private set; }

        internal bool Cleared => OldTiles is null;
        
        internal BulkReplaceDelta(List<char> oldTiles) {
            OldTiles = oldTiles;
        }

        public void Clear() {
            OldTiles = null;
        }
    }

    public void Resize(int widthPixels, int heightPixels) {
        if (Width == widthPixels / TileSizeInPixels && Height == heightPixels / TileSizeInPixels)
            return;
            
        Tiles = Tiles.CreateResized(widthPixels / TileSizeInPixels, heightPixels / TileSizeInPixels, '0');
        MarkEdited();
        CachedSprites = null;
    }


    internal AutotiledSpriteList? CachedSprites {
        get;
        set;
    }

    public AutotiledSpriteList GetSprites() {
        if (CachedSprites is { } c)
            return c;

        var sprites = Autotiler?.GetSprites(Vector2.Zero, Tiles, Color.White) 
                      ?? throw new NullReferenceException("Tried to call GetSprites on a Tilegrid when Autotiler is null!");

        sprites.TileSizeInPixels = TileSizeInPixels;
        sprites.Depth = Depth;
        CachedSprites = sprites;

        return sprites;
    }

    internal void ClearSpriteCache() {
        if (CachedSprites is { }) {
            CachedSprites = null;
        }
        MarkEdited();
    }

    public Selection? GetSelectionForArea(Rectangle area, IEditorLayer layer) {
        var handler = new TileSelectionHandler(this, area, layer);

        if (handler.AnyTileWithin())
            return new Selection() {
                Handler = handler,
            };

        return null;
    }

    #region Saving
    public static unsafe Tilegrid FromString(int widthPixels, int heightPixels, string tilesString, int tileSizeInPixels = 8) {
        var g = new Tilegrid(widthPixels, heightPixels);
        g.Tiles = TileArrayFromString(widthPixels, heightPixels, tilesString);

        return g;
    }

    public static unsafe char[,] TileArrayFromString(int widthPixels, int heightPixels, string tilesString, int tileSizeInPixels = 8) {
        tilesString = tilesString.Replace("\r", "", StringComparison.Ordinal);
        var w = widthPixels / tileSizeInPixels;
        var h = heightPixels / tileSizeInPixels;

        var tiles = new char[w,h];
        tiles.Fill('0');

        int x = 0, y = 0;
        for (int ci = 0; ci < tilesString.Length; ci++) {
            var c = tilesString[ci];

            switch (c) {
                case '\n':
                    while (x < w) {
                        tiles[x, y] = '0';
                        x++;
                    }
                    x = 0;
                    y++;
                    if (y >= h)
                        return tiles;
                    break;
                default:
                    if (x < w) {
                        tiles[x, y] = c is (char) 0 or (char) 13 ? '0' : c;
                        x++;
                    }
                    break;
            }
        }

        return tiles;
    }

    public string GetSaveString() => GetSaveString(Tiles);

    public static string GetSaveString(char[,] tiles) {
        StringBuilder saveString = new();

        var width = tiles.GetLength(0);
        var height = tiles.GetLength(1);

        // stores 1 line of text + the newline character, to reduce heap allocations
        Span<char> line = width < 2048 - 1 ? stackalloc char[width + 1] : new char[width + 1];
        for (int y = 0; y < height; y++) {
            line.Clear();
            for (int x = 0; x < width; x++) {
                var tile = tiles[x, y];
                line[x] = tile;
            }

            var endIdx = width;

            // Trim the line if it ends in air tiles
            while (endIdx > 0 && line[endIdx - 1] == '0')
                endIdx--;

            line[endIdx] = '\n';
            var slice = line[0..(endIdx + 1)];
            saveString.Append(slice);
        }

        return saveString.ToString();
    }

    private BinaryPacker.Element? _cachedElement;
    
    public BinaryPacker.Element Pack(string name) {
        if (_cachedElement is { }) {
            _cachedElement.Name = name;
            return _cachedElement;
        }
        
        var saveString = GetSaveString();

        return _cachedElement = new(name) {
            Attributes = new() {
                ["innerText"] = saveString,
            }
        };
    }

    #endregion

    #region ILuaWrapper

    private MatrixLuaWrapper? _matrixLuaWrapper;
    
    public int LuaIndex(Lua lua, long key) {
        throw new NotImplementedException();
    }

    public int LuaIndex(Lua lua, ReadOnlySpan<char> key) {
        switch (key) {
            case "matrix":
                lua.PushWrapper(_matrixLuaWrapper ??= new MatrixLuaWrapper(this));
                return 1;
        }

        return 0;
    }

    #endregion
    
    private sealed record class MatrixLuaWrapper(Tilegrid Grid) : ILuaWrapper {
        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static int Get(Lua lua) {
            var wrapper = lua.UnboxWrapper<MatrixLuaWrapper>(1);
            var x = (int) lua.ToInteger(2);
            var y = (int) lua.ToInteger(3);
            var def = lua.FastToString(4);

            var tile = wrapper.Grid.SafeTileAt(x, y, def[0]);
            lua.PushCharAsString(tile);

            return 1;
        }

        public int LuaIndex(Lua lua, long key) {
            var (y, x) = int.DivRem((int)key, Grid.Width);
            var tile = Grid.SafeTileAt(x - 1, y);
            
            lua.PushCharAsString(tile);
            
            return 1;
        }

        public unsafe int LuaIndex(Lua lua, ReadOnlySpan<char> key) {
            switch (key) {
                case "get":
                    lua.PushCFunctionPtr(&Get);
                    return 1;
            }

            return 0;
        }
    }
}
