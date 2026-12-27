namespace ExtronStudio.Gdl.Generation;

/// <summary>Which values the generator writes in members the layout does not set.</summary>
public enum GdlDefaults
{
    /// <summary>
    /// The values of the prototype (tools/gdl_lab/synthetic.py, E-012), taken from the exporter samples.
    /// GUI Designer opens, verifies and saves them; output stays byte-identical to the prototype.
    /// </summary>
    Prototype,

    /// <summary>
    /// The values GUI Designer 1.28.0.7 writes for a new object (E-029, OBJECT_MODEL.ru.md), applied type by type
    /// once each type is confirmed in GUI Designer (phase 5). Covers the page so far (E-030).
    /// </summary>
    Designer,
}
