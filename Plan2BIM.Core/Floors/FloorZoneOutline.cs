namespace Plan2BIM.Core.Floors;

/// <summary>
/// A closed outline on a zone layer (<c>FLOOR-ZONE</c>): part of a room with a finish of its own,
/// given by the label standing in it (a border, an inlay). See <see cref="FloorZonePlanner"/>.
/// </summary>
/// <param name="Handle">Drawing handle of the outline.</param>
/// <param name="SourceLayer">Source layer name.</param>
/// <param name="Loop">The outline.</param>
public sealed record class FloorZoneOutline(string Handle, string SourceLayer, FloorLoop Loop);
