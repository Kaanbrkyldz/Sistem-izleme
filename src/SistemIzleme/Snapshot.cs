using System.Collections.Generic;

namespace SistemIzleme;

public sealed record Snapshot(IReadOnlyList<SensorReading> Readings, Summary Summary);
