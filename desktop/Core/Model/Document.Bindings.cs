using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// The payload belongs to the integration. Missing is derived from the current document, never saved.
public sealed record IntegrationBinding(string Integration, int Version, string Key, string Target, bool Missing);

public sealed partial class Document
{
    public IReadOnlyList<IntegrationBinding> Bindings
    {
        get
        {
            if (Project5 is null || !frame.ContainsKey(Integrations.Field)) return [];
            HashSet<string>? targets = null;
            var result = new List<IntegrationBinding>();
            foreach (var (integration, version, binding) in IntegrationBindings.Entries(frame))
            {
                targets ??= KeysOf(new Draft(this).Screens);
                var target = binding["target"]!.GetValue<string>();
                result.Add(new(integration, version, binding["key"]!.GetValue<string>(), target, !targets.Contains(target)));
            }
            return result.AsReadOnly();
        }
    }

    public Document AddBinding(string integration, int version, string key, string target, JsonObject data)
    {
        var draft = BindingDraft(integration, key);
        RequireTarget(draft, target);
        if (version < 1) throw new InvalidOperationException("An integration needs a positive version.");
        ArgumentNullException.ThrowIfNull(data);
        var root = draft.EditFrame();
        var vendors = (root[Integrations.Field] ??= new JsonObject()).AsObject();
        if (!vendors.ContainsKey(integration))
            vendors[integration] = new JsonObject
            {
                ["version"] = version, ["bindingFormat"] = IntegrationBindings.Format, ["bindings"] = new JsonArray()
            };
        var vendor = vendors[integration]!.AsObject();
        // Never adopt or replace a vendor's unmarked legacy section implicitly.
        if (!vendor.ContainsKey("bindingFormat") || vendor["version"]!.GetValue<int>() != version)
            throw new InvalidOperationException($"Incompatible binding format or version for '{integration}'.");
        var list = vendor["bindings"]!.AsArray();
        if (list.Any(b => b!["key"]!.GetValue<string>() == key))
            throw new InvalidOperationException($"Duplicate binding '{key}' in '{integration}'.");
        list.Add(new JsonObject { ["key"] = key, ["target"] = target, ["data"] = data.DeepClone() });
        return new Document(draft);
    }

    public Document WithBindingTarget(string integration, string key, string target)
    {
        var draft = BindingDraft(integration, key);
        RequireTarget(draft, target);
        var binding = EditBinding(draft, integration, key);
        if (binding["target"]!.GetValue<string>() == target) return this;
        binding["target"] = target;
        return new Document(draft);
    }

    public Document WithoutBinding(string integration, string key)
    {
        var draft = BindingDraft(integration, key);
        var binding = EditBinding(draft, integration, key);
        binding.Parent!.AsArray().Remove(binding);
        return new Document(draft);
    }

    private Draft BindingDraft(string integration, string key)
    {
        if (Project5 is null) throw new InvalidOperationException("Bindings require a version 5 project.");
        if (!DocumentRules.IsKey(integration) || !DocumentRules.IsKey(key))
            throw new InvalidOperationException("Invalid integration or binding key.");
        return new Draft(this);
    }

    private static void RequireTarget(Draft draft, string target)
    {
        if (!DocumentRules.IsKey(target) || !KeysOf(draft.Screens).Contains(target))
            throw new InvalidOperationException($"Unknown binding target '{target}'.");
    }

    private static JsonObject EditBinding(Draft draft, string integration, string key)
    {
        foreach (var entry in IntegrationBindings.Entries(draft.EditFrame()))
            if (entry.Integration == integration && entry.Binding["key"]!.GetValue<string>() == key)
                return entry.Binding;
        throw new InvalidOperationException($"Unknown binding '{key}' in '{integration}'.");
    }
}
