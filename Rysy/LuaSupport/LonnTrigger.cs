using Rysy.Graphics;
using Rysy.Helpers;
using System.Text.Json.Serialization;

namespace Rysy.LuaSupport;

public sealed class LonnTrigger : Trigger, IHasLonnPlugin {
    private ListenableDictionaryRef<string, RegisteredLonnPlaceable> _lonnPluginRef;
    
    ListenableDictionaryRef<string, RegisteredLonnPlaceable> IHasLonnPlugin.LonnPluginRef { 
        get => _lonnPluginRef;
        set => _lonnPluginRef = value;
    }

    [JsonIgnore] 
    public LonnEntityPlugin? Plugin => _lonnPluginRef.TryGetValue(out var plugin, out var changed) 
        ? plugin.LonnEntityPlugin
        : null;
    
    // NOTE: If changing implementation, make sure logic in Placement.FillCachesNeedingFakeEntity is correct!
    public override List<string>? AssociatedMods
        => Plugin?.GetAssociatedMods?.Invoke(this) ?? base.AssociatedMods;

    public override Range NodeLimits
    {
        get {
            try {
                return Plugin?.GetNodeLimits(Room, this) ?? base.NodeLimits;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get nodeLimits for: {ToJson()}");
                return base.NodeLimits;
            }
        }
    }

    public override int InitialNodeCount
    {
        get {
            try {
                return Plugin?.NodeInitialCount?.Invoke(Room, this) ?? base.InitialNodeCount;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get nodeInitialCount for: {ToJson()}");
                return base.InitialNodeCount;
            }
        }
    }

    public override Point MinimumSize => Plugin?.GetMinimumSize?.Invoke(Room, this) ?? base.MinimumSize;

    public override string Text => Plugin?.TriggerText?.Invoke(Room, this) ?? base.Text;
    public override string SupplementaryText => Plugin?.SupplementaryText?.Invoke(Room, this) ?? base.SupplementaryText;

    // NOTE: If changing implementation, make sure logic in Placement.FillCachesNeedingFakeEntity is correct!
    public override string Category => Plugin?.TriggerCategory?.Invoke(Room, this) ?? TriggerCategories.Default;
    
    public override IEnumerable<ISprite> GetNodePathSprites() {
        var pl = Plugin;
        if (pl is null)
            return base.GetNodePathSprites();
        
        return pl.GetNodePathSprites(this, static (self, nodeIndex) => GetNodeRect(self.Nodes[nodeIndex]).Center.ToVector2());
    }
    
    public override IEnumerable<ISprite> GetAllNodeSprites() {
        if (Plugin is null)
            return [];

        string visibility;
        using (Plugin.PushToStack()) {
            visibility = Plugin.GetNodeVisibility(this);
        }

        var visible = visibility switch {
            "always" => true,
            "selected" => true,
            var other => false,
        };

        if (!visible) {
            return [];
        }

        return base.GetAllNodeSprites();
    }
}
