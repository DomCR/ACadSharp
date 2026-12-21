using System.Collections.Generic;

namespace ACadSharp.Acis;

/// <summary>
/// Content of an ACIS save file.
/// </summary>
public class AcisDocument
{
	/// <summary>
	/// File header.
	/// </summary>
	public AcisHeader Header { get; } = new();
}

public class AcisEntity
{

}