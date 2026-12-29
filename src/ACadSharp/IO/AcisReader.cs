using ACadSharp.Acis;
using ACadSharp.Entities;
using ACadSharp.IO.Acis;
using CSMath;
using CSMath.Extensions;
using System;
using System.IO;
using System.Text;

namespace ACadSharp.IO;

public class AcisReader
{
	private int _acisVerison = -1;

	private IAcisStreamReader _reader;

	public AcisDocument ReadSab(MemoryStream sab)
	{
		if (sab == null || sab.Length == 0)
		{
			throw new ArgumentException("SAB data is null or empty.", nameof(sab));
		}

		this._reader = new SabStreamReader(sab);
		return this.read();
	}

	public AcisDocument ReadSat(string sat)
	{
		if (string.IsNullOrWhiteSpace(sat))
		{
			throw new ArgumentException("SAT data is null or empty.", nameof(sat));
		}

		if (AcisEncryption.IsEncoded(sat))
		{
			sat = AcisEncryption.Decode(sat);
		}

		this._reader = new SatStreamReader(sat);
		return this.read();
	}

	private AcisDocument read()
	{
		AcisDocument document = new();
		this._reader.ReadHeader(document.Header);

		this._acisVerison = document.Header.Version;

		while (this.tryReadEntity(out AcisEntity entity))
		{
			document.Entities.Add(entity);
		}

		return document;
	}

	private void readAttributeHeader(AcisAttribute attribute)
	{
		attribute.AttributeIndex = this._reader.ReadEntityReferenceIndex();

		if (this._acisVerison >= AcisFileToken.Version700)
		{
			attribute.HistoryId = this._reader.ReadInt32();
		}

		attribute.NextAttributeIndex = this._reader.ReadEntityReferenceIndex();
		attribute.PreviousAttributeIndex = this._reader.ReadEntityReferenceIndex();
		attribute.OwnerIndex = this._reader.ReadEntityReferenceIndex();
	}

	private AcisBody readBody()
	{
		var body = new AcisBody();

		this.readCommonEntityProperties(body);

		if (this._acisVerison < AcisFileToken.Version101)
		{
			body.ShellIndex = this._reader.ReadEntityReferenceIndex();
		}
		else
		{
			body.LumpIndex = this._reader.ReadEntityReferenceIndex();
		}

		body.WireIndex = this._reader.ReadEntityReferenceIndex();
		body.TransformIndex = this._reader.ReadEntityReferenceIndex();

		return body;
	}

	private AcisEntity readCoedge()
	{
		var coedge = new AcisCoedge();

		this.readCommonEntityProperties(coedge);

		coedge.NextCoedgeIndex = this._reader.ReadEntityReferenceIndex();
		coedge.PreviousCoedgeIndex = this._reader.ReadEntityReferenceIndex();
		coedge.PartnerCoedgeIndex = this._reader.ReadEntityReferenceIndex();
		coedge.EdgeIndex = this._reader.ReadEntityReferenceIndex();

		if (this._acisVerison < AcisFileToken.Version202)
		{
			coedge.IsReversed = this._reader.ReadInt32() > 0;
		}
		else
		{
			coedge.IsReversed = this._reader.ReadFlag(AcisFileToken.Reversed, AcisFileToken.Forward);
		}

		coedge.LoopIndex = this._reader.ReadEntityReferenceIndex();

		if (this._acisVerison >= AcisFileToken.Version21800)
		{
			coedge.PersistentId = this._reader.ReadInt32();
		}

		coedge.ParameterCurveIndex = this._reader.ReadEntityReferenceIndex();

		return coedge;
	}

	private void readCommonEntityProperties(AcisEntity entity)
	{
		entity.AttributeIndex = this._reader.ReadEntityReferenceIndex();
		if (this._acisVerison >= AcisFileToken.Version700)
		{
			entity.HistoryId = this._reader.ReadInt32();
			entity.OwnerIndex = this._reader.ReadEntityReferenceIndex();
		}
	}

	private AcisEntity readConeSurface()
	{
		var surface = new AcisConeSurface();

		this.readCommonEntityProperties(surface);

		surface.RootPoint = this._reader.ReadXYZ();
		surface.Axis = this._reader.ReadXYZ();
		surface.MajorAxis = this._reader.ReadXYZ();
		surface.RadiusRatio = this._reader.ReadDouble();

		if (this._acisVerison >= AcisFileToken.Version106)
		{
			surface.CurveParameterRange = this.readInterval();
		}

		surface.SineAngle = this._reader.ReadDouble();
		surface.CosineAngle = this._reader.ReadDouble();

		if (this._acisVerison >= AcisFileToken.Version400)
		{
			surface.Radius = this._reader.ReadDouble();
		}
		else
		{
			surface.Radius = Math.Sqrt(surface.MajorAxis.GetLengthSquared());
		}

		if (this._acisVerison >= AcisFileToken.Version103)
		{
			surface.IsReversed = this._reader.ReadFlag(
				AcisFileToken.Reversed,
				AcisFileToken.Forward);
		}

		if (this._acisVerison >= AcisFileToken.Version106)
		{
			surface.URange = this.readInterval();
			surface.VRange = this.readInterval();
		}

		return surface;
	}

	private AcisEntity readEdge()
	{
		var edge = new AcisEdge();

		this.readCommonEntityProperties(edge);

		edge.StartVertexIndex = this._reader.ReadEntityReferenceIndex();
		if (this._acisVerison < AcisFileToken.Version101 || this._acisVerison >= AcisFileToken.Version500)
		{
			edge.StartParameter = this._reader.ReadDouble();
		}

		edge.EndVertexIndex = this._reader.ReadEntityReferenceIndex();
		if (this._acisVerison < AcisFileToken.Version101 || this._acisVerison >= AcisFileToken.Version500)
		{
			edge.EndParameter = this._reader.ReadDouble();
		}

		edge.CoedgeIndex = this._reader.ReadEntityReferenceIndex();
		edge.CurveIndex = this._reader.ReadEntityReferenceIndex();

		edge.IsReversed = this._reader.ReadFlag(AcisFileToken.Reversed, AcisFileToken.Forward);

		if (this._acisVerison >= AcisFileToken.Version500)
		{
			edge.Name = this._reader.ReadString();
		}

		return edge;
	}

	private AcisEntity readEntityAttribute()
	{
		var attribute = new AcisEntityAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.EntityIndex = this._reader.ReadEntityReferenceIndex();

		return attribute;
	}

	private AcisEntity readFace()
	{
		var face = new AcisFace();

		this.readCommonEntityProperties(face);

		face.NextFaceIndex = this._reader.ReadEntityReferenceIndex();
		face.LoopIndex = this._reader.ReadEntityReferenceIndex();
		face.ShellIndex = this._reader.ReadEntityReferenceIndex();
		face.SubShellIndex = this._reader.ReadEntityReferenceIndex();
		face.SurfaceIndex = this._reader.ReadEntityReferenceIndex();

		face.IsReversed = this._reader.ReadFlag(AcisFileToken.Reversed, AcisFileToken.Forward);

		if (this._acisVerison >= AcisFileToken.Version105)
		{
			face.DoubleSided = this._reader.ReadFlag(AcisFileToken.DoubleSided, AcisFileToken.SingleSided);
			if (face.DoubleSided)
			{
				face.ContainsOutside = this._reader.ReadFlag(AcisFileToken.ContainsOut, AcisFileToken.ContainsIn);
			}
		}

		return face;
	}

	private AcisEntity readGenAttribute()
	{
		var attribute = new AcisGenAttribute();

		this.readAttributeHeader(attribute);

		return attribute;
	}

	private AcisEntity readInt64Attribute()
	{
		var attribute = new AcisInt64Attribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadInt64();

		return attribute;
	}

	private AcisEntity readIntCurve()
	{
		var curve = new AcisIntCurve();

		this.readCommonEntityProperties(curve);

		curve.IsReversed = this._reader.ReadFlag(AcisFileToken.Reversed, AcisFileToken.Forward);

		while (!this._reader.ReadListTerminator(out string token))
		{
			curve.RawGeometryTokens.Add(token);
		}

		return curve;
	}

	private AcisEntity readIntegerAttribute()
	{
		var attribute = new AcisIntegerAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadInt32();

		return attribute;
	}

	private AcisInterval readInterval()
	{
		var interval = new AcisInterval();

		bool hasMinimum = this._reader.ReadFlag(
			AcisFileToken.Finite,
			AcisFileToken.Infinite);

		if (hasMinimum)
		{
			interval.Minimum = this._reader.ReadDouble();
		}

		bool hasMaximum = this._reader.ReadFlag(
			AcisFileToken.Finite,
			AcisFileToken.Infinite);

		if (hasMaximum)
		{
			interval.Maximum = this._reader.ReadDouble();
		}

		return interval;
	}

	private AcisEntity readLoop()
	{
		var loop = new AcisLoop();

		this.readCommonEntityProperties(loop);

		loop.NextLoopIndex = this._reader.ReadEntityReferenceIndex();
		loop.FirstCoedgeIndex = this._reader.ReadEntityReferenceIndex();
		loop.FaceIndex = this._reader.ReadEntityReferenceIndex();

		return loop;
	}

	private AcisEntity readLump()
	{
		var lump = new AcisLump();

		this.readCommonEntityProperties(lump);

		lump.NextLumpIndex = this._reader.ReadEntityReferenceIndex();
		lump.FirstShellIndex = this._reader.ReadEntityReferenceIndex();
		lump.BodyIndex = this._reader.ReadEntityReferenceIndex();

		return lump;
	}

	private AcisEntity readNameAttribute()
	{
		var attribute = new AcisNameAttribute();

		this.readNameAttributeHeader(attribute);

		return attribute;
	}

	private void readNameAttributeHeader(AcisNameAttribute attribute)
	{
		this.readAttributeHeader(attribute);

		attribute.CopyAction = this._reader.ReadEnum<AcisAttributeAction>();
		attribute.MergeAction = this._reader.ReadEnum<AcisMergeAction>();
		attribute.SplitAction = this._reader.ReadEnum<AcisSplitAction>();

		if (this._acisVerison >= AcisFileToken.Version600)
		{
			attribute.TransformAction = this._reader.ReadEnum<AcisAttributeAction>();
		}

		attribute.Name = this._reader.ReadString();
	}

	private AcisEntity readPersistentSubentityAttribute()
	{
		var attribute = new AcisPersistentSubentityAttribute();

		this.readAttributeHeader(attribute);

		while (!this._reader.ReadListTerminator(out string token))
		{
			if (int.TryParse(token, out int v))
			{
				attribute.PersistentSubentityIds.Add(v);
			}
		}

		return attribute;
	}

	private AcisEntity readPlaneSurface()
	{
		var surface = new AcisPlaneSurface();

		this.readCommonEntityProperties(surface);

		surface.RootPoint = this._reader.ReadXYZ();
		surface.UDirection = this._reader.ReadXYZ();

		if (this._acisVerison >= AcisFileToken.Version103)
		{
			surface.VDirection = this._reader.ReadXYZ();
			surface.IsReversed = this._reader.ReadFlag(
				AcisFileToken.ReverseV,
				AcisFileToken.ForwardV);
		}

		if (this._acisVerison >= AcisFileToken.Version106)
		{
			surface.URange = this.readInterval();
			surface.VRange = this.readInterval();
		}

		return surface;
	}

	private AcisEntity readPoint()
	{
		var point = new AcisPoint();

		this.readCommonEntityProperties(point);

		point.Location = this._reader.ReadXYZ();

		return point;
	}

	private AcisEntity readPointerAttribute()
	{
		var attribute = new AcisPointerAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.EntityIndex = this._reader.ReadEntityReferenceIndex();

		return attribute;
	}

	private AcisEntity readPositionAttribute()
	{
		var attribute = new AcisPositionAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadXYZ();

		return attribute;
	}

	private AcisEntity readRealAttribute()
	{
		var attribute = new AcisRealAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadDouble();

		return attribute;
	}

	private AcisEntity readShell()
	{
		var shell = new AcisShell();

		this.readCommonEntityProperties(shell);

		shell.NextShellIndex = this._reader.ReadEntityReferenceIndex();
		shell.FirstSubShellIndex = this._reader.ReadEntityReferenceIndex();
		shell.FirstFaceIndex = this._reader.ReadEntityReferenceIndex();
		if (this._acisVerison >= AcisFileToken.Version107)
		{
			shell.WireIndex = this._reader.ReadEntityReferenceIndex();
		}
		shell.LumpIndex = this._reader.ReadEntityReferenceIndex();

		return shell;
	}

	private AcisEntity readStraightCurve()
	{
		var curve = new AcisStraightCurve();

		this.readCommonEntityProperties(curve);

		curve.Origin = this._reader.ReadXYZ();
		curve.Direction = this._reader.ReadXYZ();

		if (this._acisVerison >= AcisFileToken.Version106)
		{
			curve.ParameterRange = this.readInterval();
		}

		return curve;
	}

	private AcisEntity readStringAttribute()
	{
		var attribute = new AcisStringAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadString();

		return attribute;
	}

	private AcisEntity readTransform()
	{
		var transform = new AcisTransform();

		this.readCommonEntityProperties(transform);

		XYZ xAxis = this._reader.ReadXYZ();
		XYZ yAxis = this._reader.ReadXYZ();
		XYZ zAxis = this._reader.ReadXYZ();
		XYZ translation = this._reader.ReadXYZ();
		double scaleFactor = this._reader.ReadDouble();

		transform.HasRotation = this._reader.ReadFlag(
			AcisFileToken.Rotate,
			AcisFileToken.NoRotate);

		transform.HasReflection = this._reader.ReadFlag(
			AcisFileToken.Reflect,
			AcisFileToken.NoReflect);

		transform.HasShear = this._reader.ReadFlag(
			AcisFileToken.Shear,
			AcisFileToken.NoShear);

		transform.Matrix = new Matrix4(
			xAxis.X * scaleFactor, yAxis.X, zAxis.X, translation.X,
			xAxis.Y, yAxis.Y * scaleFactor, zAxis.Y, translation.Y,
			xAxis.Z, yAxis.Z, zAxis.Z * scaleFactor, translation.Z,
			0.0, 0.0, 0.0, 1.0);

		return transform;
	}

	private AcisEntity readVectorAttribute()
	{
		var attribute = new AcisVectorAttribute();

		this.readNameAttributeHeader(attribute);

		attribute.Value = this._reader.ReadXYZ();

		return attribute;
	}

	private AcisEntity readVertex()
	{
		var vertex = new AcisVertex();

		this.readCommonEntityProperties(vertex);

		vertex.EdgeIndex = this._reader.ReadEntityReferenceIndex();

		if (this._acisVerison >= AcisFileToken.Version21200)
		{
			vertex.Type = (AcisVertexType)this._reader.ReadInt32();
		}

		vertex.PointIndex = this._reader.ReadEntityReferenceIndex();

		return vertex;
	}

	private bool tryReadEntity(out AcisEntity entity)
	{
		string text = this._reader.ReadEntityType();

		if (text == null
			|| text.Equals(AcisFileToken.EndOfAsmData, StringComparison.OrdinalIgnoreCase)
			|| text.Equals(AcisFileToken.EndOfAcisData, StringComparison.OrdinalIgnoreCase))
		{
			entity = null;
			return false;
		}

		switch (text.ToLower())
		{
			case AcisFileToken.AcadSolidHistoryAttribute:
				entity = this.readPersistentSubentityAttribute();
				return true;
			case AcisFileToken.GenAttribute:
				entity = this.readGenAttribute();
				break;
			case AcisFileToken.NameAttribute:
				entity = this.readNameAttribute();
				break;
			case AcisFileToken.EntityAttribute:
				entity = this.readEntityAttribute();
				break;
			case AcisFileToken.Int64Attribute:
				entity = this.readInt64Attribute();
				break;
			case AcisFileToken.IntegerAttribute:
				entity = this.readIntegerAttribute();
				break;
			case AcisFileToken.PointerAttribute:
				entity = this.readPointerAttribute();
				break;
			case AcisFileToken.PositionAttribute:
				entity = this.readPositionAttribute();
				break;
			case AcisFileToken.RealAttribute:
				entity = this.readRealAttribute();
				break;
			case AcisFileToken.StringAttribute:
				entity = this.readStringAttribute();
				break;
			case AcisFileToken.VectorAttribute:
				entity = this.readVectorAttribute();
				break;
			case AcisFileToken.Body:
				entity = this.readBody();
				break;
			case AcisFileToken.Coedge:
				entity = this.readCoedge();
				break;
			case AcisFileToken.ConeSurface:
				entity = this.readConeSurface();
				break;
			case AcisFileToken.EllipseCurve:
				entity = this.readEllipseCurve();
				break;
			case AcisFileToken.Lump:
				entity = this.readLump();
				break;
			case AcisFileToken.Shell:
				entity = this.readShell();
				break;
			case AcisFileToken.Edge:
				entity = this.readEdge();
				break;
			case AcisFileToken.Face:
				entity = this.readFace();
				break;
			case AcisFileToken.IntCurve:
				entity = this.readIntCurve();
				return true;
			case AcisFileToken.Loop:
				entity = this.readLoop();
				break;
			case AcisFileToken.PlaneSurface:
				entity = this.readPlaneSurface();
				break;
			case AcisFileToken.Point:
				entity = this.readPoint();
				break;
			case AcisFileToken.StraightCurve:
				entity = this.readStraightCurve();
				break;
			case AcisFileToken.Transform:
				entity = this.readTransform();
				break;
			case AcisFileToken.Vertex:
				entity = this.readVertex();
				break;
			default:
				throw new NotImplementedException($"Acis Entity '{text}' is not implemented.");
		}

		this._reader.ReadListTerminator();
		return true;
	}

	private AcisEntity readEllipseCurve()
	{
		var curve = new AcisEllipseCurve();

		this.readCommonEntityProperties(curve);

		curve.Center = this._reader.ReadXYZ();
		curve.Normal = this._reader.ReadXYZ();
		curve.MajorAxis = this._reader.ReadXYZ();
		curve.RadiusRatio = this._reader.ReadDouble();

		if (this._acisVerison >= AcisFileToken.Version106)
		{
			curve.ParameterRange = this.readInterval();
		}

		return curve;
	}
}