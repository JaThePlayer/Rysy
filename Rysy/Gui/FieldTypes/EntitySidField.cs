using Rysy.Helpers;

namespace Rysy.Gui.FieldTypes;

public record EntitySidField : DropdownField<string> {
    private static Cache<Dictionary<string, Searchable>> CreateCache(RegisteredPlaceableType types) {
        return PlaceableRegistry.Entities.Chain(x =>
            x.Where(y => (y.Value.Type & types) != 0)
            .ToDictionary(y => y.Key, 
                y => new Searchable(y.Key, y.Value.AssociatedModNames, y.Value.Tags)));
    }

    private static readonly Dictionary<RegisteredPlaceableType, Cache<Dictionary<string, Searchable>>> Caches = new();
    
    public EntitySidField(string @default, RegisteredPlaceableType validTypes) {
        if (!Caches.TryGetValue(validTypes, out var values)) {
            Caches[validTypes] = values = CreateCache(validTypes);
        }

        Default = @default;
        Values = _ => values.Value;
        Editable = false;
    }
}