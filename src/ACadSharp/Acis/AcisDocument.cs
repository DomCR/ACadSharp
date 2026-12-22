using System.Collections.Generic;

namespace ACadSharp.Acis;

public class AcisLump : AcisEntity
{

}

public class AcisBody : AcisEntity
{
	public int LumpIndex { get; set; }

	public int OwnerIndex { get; set; }

	public int ShellIndex { get; set; }

	public int TransformIndex { get; set; }

	public int WireIndex { get; set; }
}

/// <summary>
/// Content of an ACIS save file.
/// </summary>
public class AcisDocument
{
	public IList<AcisEntity> Entities { get; } = new List<AcisEntity>();

	/// <summary>
	/// File header.
	/// </summary>
	public AcisHeader Header { get; } = new();
}

public class AcisEntity
{
	public int AttributeIndex { get; set; }

	public int HistoryId { get; set; } = -1;
}

public class AcisAttribute : AcisEntity
{
}