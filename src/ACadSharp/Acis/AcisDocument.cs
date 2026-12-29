using CSMath;
using CSUtilities.Attributes;
using System.Collections.Generic;

namespace ACadSharp.Acis;

public enum AcisAttributeAction
{
	[StringValue("lose")]
	Lose = 0,

	[StringValue("keep")]
	Keep = 1,

	[StringValue("copy")]
	Copy = 2,

	[StringValue("custom")]
	Custom = 3
}

public enum AcisMergeAction
{
	[StringValue("lose")]
	Lose = 0,

	[StringValue("keep_kept")]
	KeepKept = 1,

	[StringValue("keep_lost")]
	KeepLost = 2,

	[StringValue("keep_one")]
	KeepOne = 3,

	[StringValue("keep_all")]
	KeepAll = 4,

	[StringValue("custom")]
	Custom = 5
}

public enum AcisSplitAction
{
	[StringValue("lose")]
	Lose = 0,

	[StringValue("ignore")]
	Ignore = 1,

	[StringValue("apply")]
	Apply = 2,

	[StringValue("custom")]
	Custom = 3
}

public enum AcisVertexType
{
	Unknown = 0,

	Tolerant = 1,

	Exact = 2
}

public class AcisAttribute : AcisEntity
{
	public int NextAttributeIndex { get; set; } = -1;

	public int PreviousAttributeIndex { get; set; } = -1;
}

public class AcisBody : AcisEntity
{
	public int LumpIndex { get; set; }

	public int ShellIndex { get; set; }

	public int TransformIndex { get; set; }

	public int WireIndex { get; set; }
}

public class AcisCoedge : AcisEntity
{
	public int EdgeIndex { get; set; } = -1;

	public bool IsReversed { get; set; }

	public int LoopIndex { get; set; } = -1;

	public int NextCoedgeIndex { get; set; } = -1;

	public int ParameterCurveIndex { get; set; } = -1;

	public int PartnerCoedgeIndex { get; set; } = -1;

	public int PersistentId { get; set; }

	public int PreviousCoedgeIndex { get; set; } = -1;
}

public class AcisConeSurface : AcisEntity
{
	public XYZ Axis { get; set; }

	public double CosineAngle { get; set; }

	public AcisInterval CurveParameterRange { get; set; }

	public bool IsReversed { get; set; }

	public XYZ MajorAxis { get; set; }

	public double Radius { get; set; }

	public double RadiusRatio { get; set; }

	public XYZ RootPoint { get; set; }

	public double SineAngle { get; set; }

	public AcisInterval URange { get; set; }

	public AcisInterval VRange { get; set; }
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

public class AcisEdge : AcisEntity
{
	public int CoedgeIndex { get; set; } = -1;

	public int CurveIndex { get; set; } = -1;

	public double EndParameter { get; set; } = 1.0;

	public int EndVertexIndex { get; set; } = -1;

	public bool IsReversed { get; set; }

	public string Name { get; set; }

	public double StartParameter { get; set; }

	public int StartVertexIndex { get; set; } = -1;
}

public class AcisEntity
{
	public int AttributeIndex { get; set; }

	public int HistoryId { get; set; } = -1;

	public int OwnerIndex { get; set; }
}

public class AcisEntityAttribute : AcisNameAttribute
{
	public int EntityIndex { get; set; } = -1;
}

public class AcisFace : AcisEntity
{
	public bool ContainsOutside { get; set; }

	public bool DoubleSided { get; set; }

	public bool IsReversed { get; set; }

	public int LoopIndex { get; set; } = -1;

	public int NextFaceIndex { get; set; } = -1;

	public int ShellIndex { get; set; } = -1;

	public int SubShellIndex { get; set; } = -1;

	public int SurfaceIndex { get; set; } = -1;
}

public class AcisGenAttribute : AcisAttribute
{
}

public class AcisInt64Attribute : AcisNameAttribute
{
	public long Value { get; set; }
}

public class AcisEllipseCurve : AcisEntity
{
	public XYZ Center { get; set; }

	public XYZ MajorAxis { get; set; }

	public XYZ Normal { get; set; }

	public AcisInterval ParameterRange { get; set; }

	public double RadiusRatio { get; set; }
}

public class AcisIntCurve : AcisEntity
{
	public bool IsReversed { get; set; }

	public List<string> RawGeometryTokens { get; } = new();
}

public class AcisIntegerAttribute : AcisNameAttribute
{
	public int Value { get; set; }
}

public class AcisInterval
{
	public double Maximum { get; set; } = double.PositiveInfinity;

	public double Minimum { get; set; } = double.NegativeInfinity;
}

public class AcisLoop : AcisEntity
{
	public int FaceIndex { get; set; } = -1;

	public int FirstCoedgeIndex { get; set; } = -1;

	public int NextLoopIndex { get; set; } = -1;
}

public class AcisLump : AcisEntity
{
	public int BodyIndex { get; set; } = -1;

	public int FirstShellIndex { get; set; } = -1;

	public int NextLumpIndex { get; set; } = -1;
}

public class AcisNameAttribute : AcisGenAttribute
{
	public AcisAttributeAction CopyAction { get; set; } = AcisAttributeAction.Lose;

	public AcisMergeAction MergeAction { get; set; } = AcisMergeAction.Lose;

	public string Name { get; set; }

	public AcisSplitAction SplitAction { get; set; } = AcisSplitAction.Lose;

	public AcisAttributeAction TransformAction { get; set; } = AcisAttributeAction.Lose;
}

public class AcisPersistentSubentityAttribute : AcisAttribute
{
	public List<int> PersistentSubentityIds { get; } = new List<int>();
}

public class AcisPlaneSurface : AcisEntity
{
	public bool IsReversed { get; set; }

	public XYZ RootPoint { get; set; }

	public XYZ UDirection { get; set; }

	public AcisInterval URange { get; set; }

	public XYZ VDirection { get; set; } = XYZ.AxisX;

	public AcisInterval VRange { get; set; }
}

public class AcisPointerAttribute : AcisNameAttribute
{
	public int EntityIndex { get; set; } = -1;
}

public class AcisPositionAttribute : AcisNameAttribute
{
	public XYZ Value { get; set; }
}

public class AcisRealAttribute : AcisNameAttribute
{
	public double Value { get; set; }
}

public class AcisShell : AcisEntity
{
	public int FirstFaceIndex { get; set; } = -1;

	public int FirstSubShellIndex { get; set; } = -1;

	public int LumpIndex { get; set; } = -1;

	public int NextShellIndex { get; set; } = -1;

	public int WireIndex { get; set; } = -1;
}

public class AcisStraightCurve : AcisEntity
{
	public XYZ Direction { get; set; }

	public XYZ Origin { get; set; }

	public AcisInterval ParameterRange { get; set; }
}

public class AcisStringAttribute : AcisNameAttribute
{
	public string Value { get; set; }
}

public class AcisTransform : AcisEntity
{
	public bool HasReflection { get; set; }

	public bool HasRotation { get; set; }

	public bool HasShear { get; set; }

	public Matrix4 Matrix { get; set; }
}

public class AcisVertex : AcisEntity
{
	public int EdgeIndex { get; set; } = -1;

	public int PointIndex { get; set; } = -1;

	public AcisVertexType Type { get; set; } = AcisVertexType.Exact;
}

internal class AcisPoint : AcisEntity
{
	public XYZ Location { get; set; }
}

public class AcisVectorAttribute : AcisNameAttribute
{
	public XYZ Value { get; set; }
}