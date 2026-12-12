using ACadSharp.Entities;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSMath;
using CSMath.Extensions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static ACadSharp.Entities.TableEntity;
using static ACadSharp.IO.Templates.CadTableEntityTemplate;
using static ACadSharp.Objects.TableStyle;

namespace ACadSharp.IO.DWG;

internal partial class DwgObjectWriter : DwgSectionIO
{
	private void writeArc(Arc arc)
	{
		this.writeCircle(arc);

		this._writer.WriteBitDouble(arc.StartAngle);
		this._writer.WriteBitDouble(arc.EndAngle);
	}

	private void writeAttDefinition(AttributeDefinition attdef)
	{
		this.writeCommonAttData(attdef);

		//R2010+:
		if (this.R2010Plus)
			//Version RC ?		Repeated??
			this._writer.WriteByte(attdef.Version);

		//Common:
		//Prompt TV 3
		this._writer.WriteVariableText(attdef.Prompt);
	}

	private void writeAttribute(AttributeEntity att)
	{
		this.writeCommonAttData(att);
	}

	private void writeCadImage(CadWipeoutBase image)
	{
		this._writer.WriteBitLong(image.ClassVersion);

		this._writer.Write3BitDouble(image.InsertPoint);
		this._writer.Write3BitDouble(image.UVector);
		this._writer.Write3BitDouble(image.VVector);

		this._writer.Write2RawDouble(image.Size);

		this._writer.WriteBitShort((short)image.Flags);
		this._writer.WriteBit(image.ClippingState);
		this._writer.WriteByte(image.Brightness);
		this._writer.WriteByte(image.Contrast);
		this._writer.WriteByte(image.Fade);

		if (this.R2010Plus)
		{
			this._writer.WriteBit(image.ClipMode == ClipMode.Inside);
		}

		this._writer.WriteBitShort((short)image.ClipType);

		switch (image.ClipType)
		{
			case ClipType.Rectangular:
				this._writer.Write2RawDouble(image.ClipBoundaryVertices[0]);
				this._writer.Write2RawDouble(image.ClipBoundaryVertices[1]);
				break;
			case ClipType.Polygonal:
				this._writer.WriteBitLong(image.ClipBoundaryVertices.Count);
				for (int i = 0; i < image.ClipBoundaryVertices.Count; i++)
				{
					this._writer.Write2RawDouble(image.ClipBoundaryVertices[i]);
				}
				break;
		}

		this._writer.HandleReference(DwgReferenceType.HardPointer, image.Definition);
		this._writer.HandleReference(DwgReferenceType.HardOwnership, image.DefinitionReactor);

		if (image.DefinitionReactor != null)
		{
			this.enqueueValidObject(image.DefinitionReactor);
		}
	}

	private void writeChildEntities(IEnumerable<Entity> entities, Seqend seqend)
	{
		if (!entities.Any())
			return;

		Entity prevHolder = this._prev;
		Entity nextHolder = this._next;
		this._prev = null;
		this._next = null;

		Entity curr = entities.First();
		for (int i = 1; i < entities.Count(); i++)
		{
			this._next = entities.ElementAt(i);
			this.writeEntity(curr);
			this._prev = curr;
			curr = this._next;
		}

		this._next = null;
		this.writeEntity(curr);

		this._prev = prevHolder;
		this._next = nextHolder;

		if (seqend != null)
		{
			this.writeSeqend(seqend);
		}
	}

	private void writeChunks(MemoryStream stream)
	{
		stream.Position = 0L;

		byte[] buffer = new byte[4096];
		var n = stream.Read(buffer, 0, buffer.Length);
		while (n == buffer.Length)
		{
			this._writer.WriteBitLong(n);
			this._writer.WriteBytes(buffer, 0, n);
			n = stream.Read(buffer, 0, buffer.Length);
		}

		this._writer.WriteBitLong(n);
		this._writer.WriteBytes(buffer, 0, n);

		this._writer.WriteBitLong(0);
	}

	private void writeCircle(Circle circle)
	{
		this._writer.Write3BitDouble(circle.Center);
		this._writer.WriteBitDouble(circle.Radius);
		this._writer.WriteBitThickness(circle.Thickness);
		this._writer.WriteBitExtrusion(circle.Normal);
	}

	private void writeCommonAttData(AttributeBase att)
	{
		this.writeTextEntity(att);

		//R2010+:
		if (this.R2010Plus)
		{
			//Version RC ?
			this._writer.WriteByte(att.Version);
		}

		//R2018+:
		if (this.R2018Plus)
		{
			if (att.MText == null)
			{
				this._writer.WriteByte((byte)AttributeType.SingleLine);
			}
			else
			{
				this._writer.WriteByte((byte)att.AttributeType);

				if (att.AttributeType == AttributeType.MultiLine ||
					att.AttributeType == AttributeType.ConstantMultiLine)
				{
					this.writeEntityMode(att.MText);

					this.writeMText(att.MText);

					//TODO: Write attribute MText data
					//Annotative data
					this._writer.WriteBitShort(0);
				}
			}
		}

		//Common:
		//Tag TV 2
		this._writer.WriteVariableText(att.Tag);
		//Field length BS 73 unused
		this._writer.WriteBitShort(0);
		//Flags RC 70 NOT bit-pair - coded.
		this._writer.WriteByte((byte)att.Flags);

		//R2007 +:
		if (this.R2007Plus)
		{
			//Lock position flag B 280
			this._writer.WriteBit(att.IsLocked);
		}
	}

	private void writeCommonDimensionData(Dimension dimension)
	{
		//R2010:
		if (this.R2010Plus)
		{
			//Version RC 280 0 = R2010
			this._writer.WriteByte(dimension.Version);
		}

		//Common:
		//Extrusion 3BD 210
		this._writer.Write3BitDouble(dimension.Normal);
		//Text midpt 2RD 11 See DXF documentation.
		this._writer.Write2RawDouble((XY)dimension.TextMiddlePoint);
		//Elevation BD 11 Z - coord for the ECS points(11, 12, 16).
		//12 (The 16 remains (0,0,0) in entgets of this entity,
		//since the 16 is not used in this type of dimension
		//and is not present in the binary form here.)
		this._writer.WriteBitDouble(dimension.InsertionPoint.Z);

		byte flags = 0;
		flags |= dimension.IsTextUserDefinedLocation ? (byte)0b00 : (byte)0b01;
		//flags |= 8;

		this._writer.WriteByte(flags);

		//User text TV 1
		this._writer.WriteVariableText(dimension.Text);

		//Text rot BD 53 See DXF documentation.
		this._writer.WriteBitDouble(dimension.TextRotation);
		//Horiz dir BD 51 See DXF documentation.
		this._writer.WriteBitDouble(dimension.HorizontalDirection);

		//Ins X - scale BD 41 Undoc'd. These apply to the insertion of the
		//Ins Y - scale BD 42 anonymous block. None of them can be
		//Ins Z - scale BD 43 dealt with via entget/entmake/entmod.
		this._writer.Write3BitDouble(new XYZ(1));
		//Ins rotation BD 54 The last 2(43 and 54) are reported by DXFOUT(when not default values).
		//ALL OF THEM can be set via DXFIN, however.
		this._writer.WriteBitDouble(0);

		//R2000 +:
		if (this.R2000Plus)
		{
			//Attachment Point BS 71
			this._writer.WriteBitShort((short)dimension.AttachmentPoint);
			//Linespacing Style BS 72
			this._writer.WriteBitShort((short)dimension.LineSpacingStyle);
			//Linespacing Factor BD 41
			this._writer.WriteBitDouble(dimension.LineSpacingFactor);
			//Actual Measurement BD 42
			this._writer.WriteBitDouble(dimension.Measurement);
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//Unknown B 73
			this._writer.WriteBit(value: false);
			//Flip arrow1 B 74
			this._writer.WriteBit(dimension.FlipArrow1);
			//Flip arrow2 B 75
			this._writer.WriteBit(dimension.FlipArrow2);
		}

		//Common:
		//12 - pt 2RD 12 See DXF documentation.
		this._writer.Write2RawDouble((XY)dimension.InsertionPoint);

		//Common Entity Handle Data
		//H 3 DIMSTYLE(hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, dimension.Style);
		//H 2 anonymous BLOCK(hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, dimension.Block);
	}

	private void writeCommonInsertData(Insert insert)
	{
		//Ins pt 3BD 10
		this._writer.Write3BitDouble(insert.InsertPoint);

		//R13-R14 Only:
		if (this.R13_14Only)
		{
			//X Scale BD 41
			this._writer.WriteBitDouble(insert.XScale);
			//Y Scale BD 42
			this._writer.WriteBitDouble(insert.YScale);
			//Z Scale BD 43
			this._writer.WriteBitDouble(insert.ZScale);
		}

		//R2000 + Only:
		if (this.R2000Plus)
		{
			var x = insert.XScale == 0 ? 1.0 : insert.XScale;
			var y = insert.YScale == 0 ? 1.0 : insert.YScale;
			var z = insert.ZScale == 0 ? 1.0 : insert.ZScale;

			//Data flags BB
			//Scale Data Varies with Data flags:
			if (x == 1.0 && y == 1.0 && z == 1.0)
			{
				//11 - scale is (1.0, 1.0, 1.0), no data stored.
				this._writer.Write2Bits(3);
			}
			else if (x == y && x == z)
			{
				//10 – 41 value stored as a RD, and 42 & 43 values are not stored, assumed equal to 41 value.
				this._writer.Write2Bits(2);
				this._writer.WriteRawDouble(x);
			}
			else if (x == 1.0)
			{
				//01 – 41 value is 1.0, 2 DD’s are present, each using 1.0 as the default value, representing the 42 and 43 values.
				this._writer.Write2Bits(1);
				this._writer.WriteBitDoubleWithDefault(y, 1.0);
				this._writer.WriteBitDoubleWithDefault(z, 1.0);
			}
			else
			{
				//00 – 41 value stored as a RD, followed by a 42 value stored as DD (use 41 for default value), and a 43 value stored as a DD(use 41 value for default value).
				this._writer.Write2Bits(0);
				this._writer.WriteRawDouble(x);
				this._writer.WriteBitDoubleWithDefault(y, x);
				this._writer.WriteBitDoubleWithDefault(z, x);
			}
		}

		//Common:
		//Rotation BD 50
		this._writer.WriteBitDouble(insert.Rotation);
		//Extrusion 3BD 210
		this._writer.Write3BitDouble(insert.Normal);
		//Has ATTRIBs B 66 Single bit; 1 if ATTRIBs follow.
		this._writer.WriteBit(insert.HasAttributes);

		//R2004+:
		if (this.R2004Plus && insert.HasAttributes)
		{
			//Owned Object Count BL Number of objects owned by this object.
			this._writer.WriteBitLong(insert.Attributes.Count);
		}

		if (insert.IsMultiple)
		{
			//Common:
			//Numcols BS 70
			this._writer.WriteBitShort((short)insert.ColumnCount);
			//Numrows BS 71
			this._writer.WriteBitShort((short)insert.RowCount);
			//Col spacing BD 44
			this._writer.WriteBitDouble(insert.ColumnSpacing);
			//Row spacing BD 45
			this._writer.WriteBitDouble(insert.RowSpacing);
		}

		//Common:
		//Common Entity Handle Data
		//H 2 BLOCK HEADER(hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, insert.Block);

		if (!insert.HasAttributes)
		{
			return;
		}

		//R13 - R2000:
		if (this._version >= ACadVersion.AC1012 && this._version <= ACadVersion.AC1015)
		{
			this._writer.HandleReference(DwgReferenceType.SoftPointer, insert.Attributes.First());
			this._writer.HandleReference(DwgReferenceType.SoftPointer, insert.Attributes.Last());
		}

		//R2004+:
		else if (this.R2004Plus)
		{
			foreach (AttributeEntity att in insert.Attributes)
			{
				//H[ATTRIB(hard owner)] Repeats “Owned Object Count” times.
				this._writer.HandleReference(DwgReferenceType.HardOwnership, att);
			}
		}

		//Common:
		//H[SEQEND(hard owner)] if 66 bit set
		this._writer.HandleReference(DwgReferenceType.HardOwnership, insert.Attributes.Seqend);
	}

	private void writeCustomTableData(TableEntity.CustomDataEntry entry)
	{
		//TV 300 Item name
		this._writer.WriteVariableText(entry.Name);
		this.writeCadValue(entry.Value);
	}

	private void writeDimensionAligned(DimensionAligned dimension)
	{
		//Common:
		//13 - pt 3BD 13 See DXF documentation.
		this._writer.Write3BitDouble(dimension.FirstPoint);
		//14 - pt 3BD 14 See DXF documentation.
		this._writer.Write3BitDouble(dimension.SecondPoint);
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);

		//Ext ln rot BD 52 Extension line rotation; see DXF documentation.
		this._writer.WriteBitDouble(dimension.ExtLineRotation);
	}

	private void writeDimensionAngular2Line(DimensionAngular2Line dimension)
	{
		//Common:
		//16-pt 2RD 16 See DXF documentation.
		this._writer.Write2RawDouble((XY)dimension.DimensionArc);

		//13 - pt 3BD 13 See DXF documentation.
		this._writer.Write3BitDouble(dimension.FirstPoint);
		//14 - pt 3BD 14 See DXF documentation.
		this._writer.Write3BitDouble(dimension.SecondPoint);
		//15-pt 3BD 15 See DXF documentation.
		this._writer.Write3BitDouble(dimension.AngleVertex);
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
	}

	private void writeDimensionAngular3Pt(DimensionAngular3Pt dimension)
	{
		//Common:
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
		//13 - pt 3BD 13 See DXF documentation.
		this._writer.Write3BitDouble(dimension.FirstPoint);
		//14 - pt 3BD 14 See DXF documentation.
		this._writer.Write3BitDouble(dimension.SecondPoint);
		//15-pt 3BD 15 See DXF documentation.
		this._writer.Write3BitDouble(dimension.AngleVertex);
	}

	private void writeDimensionArc(DimensionArc dimension)
	{
		//Common:
		//Dim line arc point 3BD 10
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
		//Extension line 1 point 3BD 13
		this._writer.Write3BitDouble(dimension.FirstPoint);
		//Extension line 2 point 3BD 14
		this._writer.Write3BitDouble(dimension.SecondPoint);
		//Arc center 3BD 15
		this._writer.Write3BitDouble(dimension.Center);
		//Is partial? B 70
		this._writer.WriteBit(dimension.IsPartial);
		//Start angle (radians) BD 40
		this._writer.WriteBitDouble(dimension.StartAngle);
		//End angle (radians) BD 41
		this._writer.WriteBitDouble(dimension.EndAngle);
		//Has leader? B 71
		this._writer.WriteBit(dimension.HasLeader);
		//Leader point 1 3BD 16
		this._writer.Write3BitDouble(dimension.LeaderPoint1);
		//Leader point 2 3BD 17
		this._writer.Write3BitDouble(dimension.LeaderPoint2);
	}

	private void writeDimensionDiameter(DimensionDiameter dimension)
	{
		//Common:
		//15-pt 3BD 15 See DXF documentation.
		this._writer.Write3BitDouble(dimension.AngleVertex);
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
		//Leader len D 40 Leader length.
		this._writer.WriteBitDouble(dimension.LeaderLength);
	}

	private void writeDimensionLinear(DimensionLinear dimension)
	{
		this.writeDimensionAligned(dimension);

		//Dim rot BD 50 Linear dimension rotation; see DXF documentation.
		this._writer.WriteBitDouble(dimension.Rotation);
	}

	private void writeDimensionOrdinate(DimensionOrdinate dimension)
	{
		//Common:
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
		//13 - pt 3BD 13 See DXF documentation.
		this._writer.Write3BitDouble(dimension.FeatureLocation);
		//14 - pt 3BD 14 See DXF documentation.
		this._writer.Write3BitDouble(dimension.LeaderEndpoint);

		byte flag = (byte)(dimension.IsOrdinateTypeX ? 1 : 0);
		this._writer.WriteByte(flag);
	}

	private void writeDimensionRadius(DimensionRadius dimension)
	{
		//Common:
		//10 - pt 3BD 10 See DXF documentation.
		this._writer.Write3BitDouble(dimension.DefinitionPoint);
		//15-pt 3BD 15 See DXF documentation.
		this._writer.Write3BitDouble(dimension.AngleVertex);
		//Leader len D 40 Leader length.
		this._writer.WriteBitDouble(dimension.LeaderLength);
	}

	private void writeEllipse(Ellipse ellipse)
	{
		this._writer.Write3BitDouble(ellipse.Center);
		this._writer.Write3BitDouble(ellipse.MajorAxisEndPoint);
		this._writer.Write3BitDouble(ellipse.Normal);
		this._writer.WriteBitDouble(ellipse.RadiusRatio);
		this._writer.WriteBitDouble(ellipse.StartParameter);
		this._writer.WriteBitDouble(ellipse.EndParameter);
	}

	private void writeEntity(Entity entity)
	{
		List<Entity> children = new List<Entity>();
		Seqend seqend = null;

		this.writeCommonEntityData(entity);

		switch (entity)
		{
			case Arc arc:
				this.writeArc(arc);
				break;
			case Circle circle:
				this.writeCircle(circle);
				break;
			case Dimension dimension:
				this.writeCommonDimensionData(dimension);
				switch (dimension)
				{
					case DimensionLinear linear:
						this.writeDimensionLinear(linear);
						break;
					case DimensionAligned aligned:
						this.writeDimensionAligned(aligned);
						break;
					case DimensionRadius radius:
						this.writeDimensionRadius(radius);
						break;
					case DimensionAngular2Line angular2Line:
						this.writeDimensionAngular2Line(angular2Line);
						break;
					case DimensionAngular3Pt angular3pt:
						this.writeDimensionAngular3Pt(angular3pt);
						break;
					case DimensionArc arc:
						this.writeDimensionArc(arc);
						break;
					case DimensionDiameter diamenter:
						this.writeDimensionDiameter(diamenter);
						break;
					case DimensionOrdinate ordinate:
						this.writeDimensionOrdinate(ordinate);
						break;
					default:
						throw new NotImplementedException($"Dimension not implemented : {entity.GetType().FullName}");
				}
				break;
			case Ellipse ellipse:
				this.writeEllipse(ellipse);
				break;
			case TableEntity tableEntity:
				this.writeTableEntity(tableEntity);
				break;
			case Insert insert:
				this.writeInsert(insert);

				children.AddRange(insert.Attributes);

				seqend = insert.Attributes.Seqend;
				break;
			case Face3D face3D:
				this.writeFace3D(face3D);
				break;
			case Hatch hatch:
				this.writeHatch(hatch);
				break;
			case Leader l:
				this.writeLeader(l);
				break;
			case Line l:
				this.writeLine(l);
				break;
			case LwPolyline lwpolyline:
				this.writeLwPolyline(lwpolyline);
				break;
			case Mesh mesh:
				this.writeMesh(mesh);
				break;
			case MLine mLine:
				this.writeMLine(mLine);
				break;
			case MText mtext:
				this.writeMText(mtext);
				break;
			case MultiLeader multiLeader:
				this.writeMultiLeader(multiLeader);
				break;
			case Ole2Frame ole2Frame:
				this.writeOle2Frame(ole2Frame);
				break;
			case PdfUnderlay pdfUnderlay:
				this.writePdfUnderlay(pdfUnderlay);
				break;
			case Point p:
				this.writePoint(p);
				break;
			case IPolyline pline:
				switch (pline)
				{
					case PolyfaceMesh faceMesh:
						this.writePolyfaceMesh(faceMesh);
						children.AddRange(faceMesh.Faces);
						children.AddRange(faceMesh.Vertices);
						seqend = faceMesh.Vertices.Seqend;
						break;
					case Polyline2D pline2d:
						this.writePolyline2D(pline2d);
						children.AddRange(pline2d.Vertices);
						seqend = pline2d.Vertices.Seqend;
						break;
					case Polyline3D pline3d:
						this.writePolyline3D(pline3d);
						children.AddRange(pline3d.Vertices);
						seqend = pline3d.Vertices.Seqend;
						break;
					case PolygonMesh polygonMesh:
						this.writePolygonMesh(polygonMesh);
						children.AddRange(polygonMesh.Vertices);
						seqend = polygonMesh.Vertices.Seqend;
						break;
					default:
						throw new NotImplementedException($"Polyline not implemented : {entity.GetType().FullName}");
				}
				break;
			case ProxyEntity proxyEntity:
				this.writeProxyEntity(proxyEntity);
				break;
			case Ray ray:
				this.writeRay(ray);
				break;
			case Shape shape:
				this.writeShape(shape);
				break;
			case Solid solid:
				this.writeSolid(solid);
				break;
			case Solid3D solid3d:
				this.writeSolid3D(solid3d);
				break;
			case Spline spline:
				this.writeSpline(spline);
				break;
			case ExtrudedSurface extrudedSurface:
				this.writeExtrudedSurface(extrudedSurface);
				break;
			case LoftedSurface loftedSurface:
				this.writeLoftedSurface(loftedSurface);
				break;
			case RevolvedSurface revolvedSurface:
				this.writeRevolvedSurface(revolvedSurface);
				break;
			case SweptSurface sweptSurface:
				this.writeSweptSurface(sweptSurface);
				break;
			case Surface surface:
				this.writeSurface(surface);
				break;
			case Region region:
				this.writeModelerGeometry(region);
				break;
			case CadBody body:
				this.writeModelerGeometry(body);
				break;
			case CadWipeoutBase image:
				this.writeCadImage(image);
				break;
			case TextEntity text:
				switch (text)
				{
					case AttributeEntity att:
						this.writeAttribute(att);
						break;
					case AttributeDefinition attdef:
						this.writeAttDefinition(attdef);
						break;
					case TextEntity textEntity:
						this.writeTextEntity(textEntity);
						break;
					default:
						throw new NotImplementedException($"TextEntity not implemented : {entity.GetType().FullName}");
				}
				break;
			case Tolerance tolerance:
				this.writeTolerance(tolerance);
				break;
			case Vertex vertex:
				switch (vertex)
				{
					case Vertex2D vertex2D:
						this.writeVertex2D(vertex2D);
						break;
					case VertexFaceRecord faceRecord:
						this.writeFaceRecord(faceRecord);
						break;
					case Vertex3D:
					case VertexFaceMesh:
					case PolygonMeshVertex:
						this.writeVertex(vertex);
						break;
					default:
						throw new NotImplementedException($"Vertex not implemented : {entity.GetType().FullName}");
				}
				break;
			case Viewport viewport:
				this.writeViewport(viewport);
				break;
			case XLine xline:
				this.writeXLine(xline);
				break;
			default:
				throw new NotImplementedException($"Entity not implemented : {entity.GetType().FullName}");
		}

		this.registerObject(entity);

		this.writeChildEntities(children, seqend);
	}

	private void writeExtrudedSurface(ExtrudedSurface extrudedSurface)
	{
		this.writeSurface(extrudedSurface);

		this._writer.WriteBitDouble(extrudedSurface.DraftAngle);
		this._writer.WriteBitDouble(extrudedSurface.DraftStartDistance);
		this._writer.WriteBitDouble(extrudedSurface.DraftEndDistance);
		this._writer.WriteBitDouble(extrudedSurface.TwistAngle);
		this._writer.WriteBitDouble(extrudedSurface.ScaleFactor);
		this._writer.WriteBitDouble(extrudedSurface.AlignAngle);
		this._writer.WriteBit(extrudedSurface.IsSolid);
		this._writer.WriteBitShort((short)extrudedSurface.SweepAlignment);
		this._writer.WriteBitShort(extrudedSurface.Unknown71);
		this._writer.WriteBit(extrudedSurface.AlignStart);
		this._writer.WriteBit(extrudedSurface.Bank);
		this._writer.WriteBit(extrudedSurface.BasePointSet);
		this._writer.Write3BitDouble(extrudedSurface.ReferenceVector);
		this._writer.WriteBit(extrudedSurface.SweepEntityTransformComputed);
		this._writer.WriteBit(extrudedSurface.PathEntityTransformComputed);
		this.writeMatrix4(extrudedSurface.SweepEntityTransform);
		this.writeMatrix4(extrudedSurface.PathEntityTransform);

		this._writer.Write3BitDouble(extrudedSurface.Direction);
		this.writeMatrix4(extrudedSurface.ExtrusionTransform);

		this.writeSurfaceEntityData(extrudedSurface.ClassId ?? 0, extrudedSurface.BinaryData);
	}

	private void writeFace3D(Face3D face)
	{
		//R13 - R14 Only:
		if (this.R13_14Only)
		{
			//1st corner 3BD 10
			this._writer.Write3BitDouble(face.FirstCorner);
			//2nd corner 3BD 11
			this._writer.Write3BitDouble(face.SecondCorner);
			//3rd corner 3BD 12
			this._writer.Write3BitDouble(face.ThirdCorner);
			//4th corner 3BD 13
			this._writer.Write3BitDouble(face.FourthCorner);
			//Invis flags BS 70 Invisible edge flags
			this._writer.WriteBitShort((short)face.Flags);
		}

		//R2000 +:
		if (this.R2000Plus)
		{
			bool noFlags = face.Flags == InvisibleEdgeFlags.None;
			//Has no flag ind. B
			this._writer.WriteBit(noFlags);

			bool zIsZero = face.FirstCorner.Z == 0.0;
			//Z is zero bit B
			this._writer.WriteBit(zIsZero);

			//1st corner x RD 10
			this._writer.WriteRawDouble(face.FirstCorner.X);
			//1st corner y RD 20
			this._writer.WriteRawDouble(face.FirstCorner.Y);

			if (!zIsZero)
			{
				//1st corner z RD 30 Present only if “Z is zero bit” is 0.
				this._writer.WriteRawDouble(face.FirstCorner.Z);
			}

			//2nd corner 3DD 11 Use 10 value as default point
			this._writer.Write3BitDoubleWithDefault(face.SecondCorner, face.FirstCorner);
			//3rd corner 3DD 12 Use 11 value as default point
			this._writer.Write3BitDoubleWithDefault(face.ThirdCorner, face.SecondCorner);
			//4th corner 3DD 13 Use 12 value as default point
			this._writer.Write3BitDoubleWithDefault(face.FourthCorner, face.ThirdCorner);

			//Invis flags BS 70 Present it “Has no flag ind.” is 0.
			if (!noFlags)
			{
				this._writer.WriteBitShort((short)face.Flags);
			}
		}
	}

	private void writeFaceRecord(VertexFaceRecord face)
	{
		//Vert index BS 71 1 - based vertex index(see DXF doc)
		this._writer.WriteBitShort(face.Index1);
		//Vert index BS 72 1 - based vertex index(see DXF doc)
		this._writer.WriteBitShort(face.Index2);
		//Vert index BS 73 1 - based vertex index(see DXF doc)
		this._writer.WriteBitShort(face.Index3);
		//Vert index BS 74 1 - based vertex index(see DXF doc)
		this._writer.WriteBitShort(face.Index4);
	}

	private void writeGuid(System.Guid guid)
	{
		byte[] array = guid.ToByteArray();
		this._writer.WriteBitLong(BitConverter.ToInt32(array, 0));
		this._writer.WriteBitShort(BitConverter.ToInt16(array, 4));
		this._writer.WriteBitShort(BitConverter.ToInt16(array, 6));
		this._writer.WriteByte(array[8]);
		this._writer.WriteByte(array[9]);
		this._writer.WriteByte(array[10]);
		this._writer.WriteByte(array[11]);
		this._writer.WriteByte(array[12]);
		this._writer.WriteByte(array[13]);
		this._writer.WriteByte(array[14]);
		this._writer.WriteByte(array[15]);
	}

	private void writeHatch(Hatch hatch)
	{
		//R2004+:
		if (this.R2004Plus)
		{
			HatchGradientPattern gradient = hatch.GradientColor; //TODO: set default ?? HatchGradientPattern.Default;

			//Is Gradient Fill BL 450 Non-zero indicates a gradient fill is used.
			this._writer.WriteBitLong(gradient.Enabled ? 1 : 0);

			//Reserved BL 451
			this._writer.WriteBitLong(gradient.Reserved);
			//Gradient Angle BD 460
			this._writer.WriteBitDouble(gradient.Angle);
			//Gradient Shift BD 461
			this._writer.WriteBitDouble(gradient.Shift);
			//Single Color Grad.BL 452
			this._writer.WriteBitLong(gradient.IsSingleColorGradient ? 1 : 0);
			//Gradient Tint BD 462
			this._writer.WriteBitDouble(gradient.ColorTint);

			//# of Gradient Colors BL 453
			this._writer.WriteBitLong(gradient.Colors.Count);
			foreach (GradientColor color in gradient.Colors)
			{
				//Gradient Value double BD 463
				this._writer.WriteBitDouble(color.Value);
				//RGB Color
				this._writer.WriteCmColor(color.Color);
			}

			//Gradient Name TV 470
			this._writer.WriteVariableText(gradient.Name);
		}

		//Common:
		//Z coord BD 30 X, Y always 0.0
		this._writer.WriteBitDouble(hatch.Elevation);
		//Extrusion 3BD 210
		this._writer.Write3BitDouble(hatch.Normal);
		//Name TV 2 name of hatch
		this._writer.WriteVariableText(hatch.Pattern.Name);
		//Solidfill B 70 1 if solidfill, else 0
		this._writer.WriteBit(hatch.IsSolid);
		//Associative B 71 1 if associative, else 0
		this._writer.WriteBit(hatch.IsAssociative);

		//Numpaths BL 91 Number of paths enclosing the hatch
		this._writer.WriteBitLong(hatch.Paths.Count);
		bool hasDerivedBoundary = false;
		foreach (Hatch.BoundaryPath boundaryPath in hatch.Paths)
		{
			//Pathflag BL 92 Path flag
			this._writer.WriteBitLong((int)boundaryPath.Flags);

			if (boundaryPath.Flags.HasFlag(BoundaryPathFlags.Derived))
			{
				hasDerivedBoundary = true;
			}

			if (boundaryPath.Flags.HasFlag(BoundaryPathFlags.Polyline))
			{
				Hatch.BoundaryPath.Polyline pline = boundaryPath.Edges.First() as Hatch.BoundaryPath.Polyline;

				//bulgespresent B 72 bulges are present if 1
				this._writer.WriteBit(pline.HasBulge);
				//closed B 73 1 if closed
				this._writer.WriteBit(pline.IsClosed);

				//numpathsegs BL 91 number of path segments
				this._writer.WriteBitLong(pline.Vertices.Count);
				for (var i = 0; i < pline.Vertices.Count; ++i)
				{
					var vertex = pline.Vertices[i];

					this._writer.Write2RawDouble(new XY(vertex.X, vertex.Y));
					if (pline.HasBulge)
					{
						this._writer.WriteBitDouble(vertex.Z);
					}
				}
			}
			else
			{
				//Numpathsegs BL 93 number of segments in this path
				this._writer.WriteBitLong(boundaryPath.Edges.Count);
				foreach (var edge in boundaryPath.Edges)
				{
					//pathtypestatus RC 72 type of path
					this._writer.WriteByte((byte)edge.Type);

					switch (edge)
					{
						case Hatch.BoundaryPath.Line line:
							//pt0 2RD 10 first endpoint
							this._writer.Write2RawDouble(line.Start);
							//pt1 2RD 11 second endpoint
							this._writer.Write2RawDouble(line.End);
							break;
						case Hatch.BoundaryPath.Arc arc:
							//pt0 2RD 10 center
							this._writer.Write2RawDouble(arc.Center);
							//radius BD 40 radius
							this._writer.WriteBitDouble(arc.Radius);
							//startangle BD 50 start angle
							this._writer.WriteBitDouble(arc.StartAngle);
							//endangle BD 51 endangle
							this._writer.WriteBitDouble(arc.EndAngle);
							//isccw B 73 1 if counter clockwise, otherwise 0
							this._writer.WriteBit(arc.CounterClockWise);
							break;
						case Hatch.BoundaryPath.Ellipse ellispe:
							//pt0 2RD 10 center
							this._writer.Write2RawDouble(ellispe.Center);
							//endpoint 2RD 11 endpoint of major axis
							this._writer.Write2RawDouble(ellispe.MajorAxisEndPoint);
							//minormajoratio BD 40 ratio of minor to major axis
							this._writer.WriteBitDouble(ellispe.RadiusRatio);
							//startangle BD 50 start angle
							this._writer.WriteBitDouble(ellispe.StartAngle);
							//endangle BD 51 endangle
							this._writer.WriteBitDouble(ellispe.EndAngle);
							//isccw B 73 1 if counter clockwise; otherwise 0
							this._writer.WriteBit(ellispe.CounterClockWise);
							break;
						case Hatch.BoundaryPath.Spline splineEdge:
							//degree BL 94 degree of the spline
							this._writer.WriteBitLong(splineEdge.Degree);
							//isrational B 73 1 if rational(has weights), else 0
							this._writer.WriteBit(splineEdge.IsRational);
							//isperiodic B 74 1 if periodic, else 0
							this._writer.WriteBit(splineEdge.IsPeriodic);

							//numknots BL 95 number of knots
							this._writer.WriteBitLong(splineEdge.Knots.Count);
							//numctlpts BL 96 number of control points
							this._writer.WriteBitLong(splineEdge.ControlPoints.Count);
							foreach (double k in splineEdge.Knots)
							{
								//knot BD 40 knot value
								this._writer.WriteBitDouble(k);
							}

							for (int p = 0; p < splineEdge.ControlPoints.Count; ++p)
							{
								//pt0 2RD 10 control point
								this._writer.Write2RawDouble((XY)splineEdge.ControlPoints[p]);

								if (splineEdge.IsRational)
									//weight BD 40 weight
									this._writer.WriteBitDouble(splineEdge.ControlPoints[p].Z);
							}

							//R24:
							if (this.R2010Plus)
							{
								//Numfitpoints BL 97 number of fit points
								this._writer.WriteBitLong(splineEdge.FitPoints.Count);
								if (splineEdge.FitPoints.Any())
								{
									foreach (XY fp in splineEdge.FitPoints)
									{
										//Fitpoint 2RD 11
										this._writer.Write2RawDouble(fp);
									}

									//Start tangent 2RD 12
									this._writer.Write2RawDouble(splineEdge.StartTangent);
									//End tangent 2RD 13
									this._writer.Write2RawDouble(splineEdge.EndTangent);
								}
							}
							break;
						default:
							throw new ArgumentException($"Unrecognized Boundary type: {boundaryPath.GetType().FullName}");
					}
				}
			}

			//numboundaryobjhandles BL 97 Number of boundary object handles for this path
			this._writer.WriteBitLong(boundaryPath.Entities.Count);
			foreach (Entity e in boundaryPath.Entities)
			{
				//boundaryhandle H 330 boundary handle(soft pointer)
				this._writer.HandleReference(DwgReferenceType.SoftPointer, e);
			}
		}

		//style BS 75 style of hatch 0==odd parity, 1==outermost, 2==whole area
		this._writer.WriteBitShort((short)hatch.Style);
		//patterntype BS 76 pattern type 0==user-defined, 1==predefined, 2==custom
		this._writer.WriteBitShort((short)hatch.PatternType);

		if (!hatch.IsSolid)
		{
			HatchPattern pattern = hatch.Pattern;
			this._writer.WriteBitDouble(hatch.PatternAngle);
			this._writer.WriteBitDouble(hatch.PatternScale);
			this._writer.WriteBit(hatch.IsDouble);

			this._writer.WriteBitShort((short)pattern.Lines.Count);
			foreach (var line in pattern.Lines)
			{
				//angle BD 53 line angle
				this._writer.WriteBitDouble(line.Angle);
				//pt0 2BD 43 / 44 pattern through this point(X, Y)
				this._writer.Write2BitDouble(line.BasePoint);
				//offset 2BD 45 / 56 pattern line offset
				this._writer.Write2BitDouble(line.Offset);

				//  numdashes BS 79 number of dash length items
				this._writer.WriteBitShort((short)line.DashLengths.Count);
				foreach (double dl in line.DashLengths)
				{
					//dashlength BD 49 dash length
					this._writer.WriteBitDouble(dl);
				}
			}
		}

		if (hasDerivedBoundary)
		{
			//pixelsize BD 47 pixel size
			this._writer.WriteBitDouble(hatch.PixelSize);
		}

		//numseedpoints BL 98 number of seed points
		this._writer.WriteBitLong(hatch.SeedPoints.Count);
		foreach (XY sp in hatch.SeedPoints)
		{
			//pt0 2RD 10 seed point
			this._writer.Write2RawDouble(sp);
		}
	}

	private void writeInsert(Insert insert)
	{
		this.writeCommonInsertData(insert);

		if (insert.IsMultiple)
		{
			this._writer.WriteBitShort((short)insert.ColumnCount);
			this._writer.WriteBitShort((short)insert.RowCount);
			this._writer.WriteBitDouble(insert.ColumnSpacing);
			this._writer.WriteBitDouble(insert.RowSpacing);
		}
	}

	private void writeLeader(Leader leader)
	{
		//Unknown bit B --- Always seems to be 0.
		this._writer.WriteBit(false);

		//Annot type BS --- Annotation type (NOT bit-coded):
		this._writer.WriteBitShort((short)leader.CreationType);
		//path type BS ---
		this._writer.WriteBitShort((short)leader.PathType);

		//numpts BL --- number of points
		this._writer.WriteBitLong(leader.Vertices.Count);
		foreach (XYZ v in leader.Vertices)
		{
			//point 3BD 10 As many as counter above specifies.
			this._writer.Write3BitDouble(v);
		}

		//Origin 3BD --- The leader plane origin (by default it’s the first point).
		this._writer.Write3BitDouble(leader.Vertices.FirstOrDefault());
		//Extrusion 3BD 210
		this._writer.Write3BitDouble(leader.Normal);
		//x direction 3BD 211
		this._writer.Write3BitDouble(leader.HorizontalDirection);
		//offsettoblockinspt 3BD 212 Used when the BLOCK option is used. Seems to be an unused feature.
		this._writer.Write3BitDouble(leader.BlockOffset);

		//R14+:
		if (this._version >= ACadVersion.AC1014)
		{
			//Endptproj 3BD --- A non-planar leader gives a point that projects the endpoint back to the annotation.
			this._writer.Write3BitDouble(leader.AnnotationOffset);
		}

		//R13-R14 Only:
		if (this.R13_14Only)
		{
			//DIMGAP BD --- The value of DIMGAP in the associated DIMSTYLE at the time of creation, multiplied by the dimscale in that dimstyle.
			this._writer.WriteBitDouble(leader.Style.DimensionLineGap);
		}

		//Common:
		if (this._version <= ACadVersion.AC1021)
		{
			//Box height BD 40 MTEXT extents height. (A text box is slightly taller, probably by some DIMvar amount.)
			this._writer.WriteBitDouble(leader.TextHeight);
			//Box width BD 41 MTEXT extents width. (A text box is slightly wider, probably by some DIMvar amount.)
			this._writer.WriteBitDouble(leader.TextWidth);
		}

		//Hooklineonxdir B hook line is on x direction if 1
		this._writer.WriteBit(leader.HookLineDirection == HookLineDirection.Same);
		//Arrowheadon B arrowhead on indicator
		this._writer.WriteBit(leader.ArrowHeadEnabled);

		//R13-R14 Only:
		if (this.R13_14Only)
		{
			//Arrowheadtype BS arrowhead type
			this._writer.WriteBitShort(0);
			//Dimasz BD DIMASZ at the time of creation, multiplied by DIMSCALE
			this._writer.WriteBitDouble(leader.Style.ArrowSize * leader.Style.ScaleFactor);
			//Unknown B
			this._writer.WriteBit(false);
			//Unknown B
			this._writer.WriteBit(false);
			//Unknown BS
			this._writer.WriteBitShort(0);
			//Byblockcolor BS
			this._writer.WriteBitShort(0);
			//Unknown B
			this._writer.WriteBit(false);
			//Unknown B
			this._writer.WriteBit(false);
		}

		//R2000+:
		if (this.R2000Plus)
		{
			//Unknown BS
			this._writer.WriteBitShort(0);
			//Unknown B
			this._writer.WriteBit(false);
			//Unknown B
			this._writer.WriteBit(false);
		}

		//H 340 Associated annotation
		this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		//H 2 DIMSTYLE (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, leader.Style);
	}

	private void writeLeaderLine(MultiLeaderObjectContextData.LeaderLine leaderLine)
	{
		//	Points
		//	BL	-	Number of points
		//	3BD		10		Point
		this._writer.WriteBitLong(leaderLine.Points.Count);
		foreach (XYZ point in leaderLine.Points)
		{
			//	3BD		10		Point
			this._writer.Write3BitDouble(point);
		}

		//Add optional Break Info (one or more)
		//BL	Break info count
		this._writer.WriteBitLong(leaderLine.BreakInfoEntries.Count);
		foreach (var item in leaderLine.BreakInfoEntries)
		{
			//BL	90		Segment index
			this._writer.WriteBitLong(item.SegmentIndex);

			//Start/end point pairs
			//3BD	12	End point
			this._writer.WriteBitLong(item.StartEndPoints.Count);
			foreach (MultiLeaderObjectContextData.StartEndPointPair sep in item.StartEndPoints)
			{
				//3BD	11	Start Point
				this._writer.Write3BitDouble(sep.StartPoint);
				//3BD	12	End point
				this._writer.Write3BitDouble(sep.EndPoint);
			}
		}

		//	BL	91	Leader line index
		this._writer.WriteBitLong(leaderLine.Index);

		if (this.R2010Plus)
		{
			//	BS	170	Leader type(0 = invisible leader, 1 = straight leader, 2 = spline leader)
			this._writer.WriteBitShort((short)leaderLine.PathType);
			//	CMC	92	Line color
			this._writer.WriteCmColor(leaderLine.LineColor);

			//	H	340	Line type handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, leaderLine.LineType);

			//	BL	171	Line weight
			this._writer.WriteBitLong((short)leaderLine.LineWeight);
			//	BD	40	Arrow size
			this._writer.WriteBitDouble(leaderLine.ArrowheadSize);

			//	H	341	Arrow symbol handle(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, leaderLine.Arrowhead);

			//	BL	93	Override flags (1 = leader type, 2 = line color, 4 = line type, 8 = line weight, 16 = arrow size, 32 = arrow symbol(handle)
			this._writer.WriteBitLong((short)leaderLine.OverrideFlags);
		}
	}

	private void writeLeaderRoot(MultiLeaderObjectContextData.LeaderRoot leaderRoot)
	{
		//	B		290		Is content valid(ODA writes true)/DXF: Has Set Last Leader Line Point
		this._writer.WriteBit(leaderRoot.ContentValid);
		//	B		291		Unknown(ODA writes true)/DXF: Has Set Dogleg Vector
		this._writer.WriteBit(leaderRoot.Unknown);
		//	3BD		10		Connection point/DXF: Last Leader Line Point
		this._writer.Write3BitDouble(leaderRoot.ConnectionPoint);
		//	3BD		11		Direction/DXF: Dogleg vector
		this._writer.Write3BitDouble(leaderRoot.Direction);

		//	Break start/end point pairs
		//	BL		Number of break start / end point pairs
		//	3BD		12		Break start point
		//	3BD		13		Break end point
		this._writer.WriteBitLong(leaderRoot.BreakStartEndPointsPairs.Count);
		foreach (MultiLeaderObjectContextData.StartEndPointPair startEndPointPair in leaderRoot.BreakStartEndPointsPairs)
		{
			this._writer.Write3BitDouble(startEndPointPair.StartPoint);
			this._writer.Write3BitDouble(startEndPointPair.EndPoint);
		}

		//	BL		90		Leader index
		this._writer.WriteBitLong(leaderRoot.LeaderIndex);
		//	BD		40		Landing distance
		this._writer.WriteBitDouble(leaderRoot.LandingDistance);

		//	Leader lines
		//	BL		Number of leader lines
		this._writer.WriteBitLong(leaderRoot.Lines.Count);
		foreach (MultiLeaderObjectContextData.LeaderLine leaderLine in leaderRoot.Lines)
		{
			this.writeLeaderLine(leaderLine);
		}

		if (this.R2010Plus)
		{
			//	BS	271	Attachment direction(0 = horizontal, 1 = vertical, default is 0)
			this._writer.WriteBitShort((short)leaderRoot.TextAttachmentDirection);
		}
	}

	private void writeLine(Line line)
	{
		//R13-R14 Only:
		if (this.R13_14Only)
		{
			//Start pt 3BD 10
			this._writer.Write3BitDouble(line.StartPoint);
			//End pt 3BD 11
			this._writer.Write3BitDouble(line.EndPoint);
		}

		//R2000+:
		if (this.R2000Plus)
		{
			//Z’s are zero bit B
			bool flag = line.StartPoint.Z == 0.0 && line.EndPoint.Z == 0.0;
			this._writer.WriteBit(flag);

			//Start Point x RD 10
			this._writer.WriteRawDouble(line.StartPoint.X);
			//End Point x DD 11 Use 10 value for default
			this._writer.WriteBitDoubleWithDefault(line.EndPoint.X, line.StartPoint.X);
			//Start Point y RD 20
			this._writer.WriteRawDouble(line.StartPoint.Y);
			//End Point y DD 21 Use 20 value for default
			this._writer.WriteBitDoubleWithDefault(line.EndPoint.Y, line.StartPoint.Y);

			if (!flag)
			{
				//Start Point z RD 30 Present only if “Z’s are zero bit” is 0
				this._writer.WriteRawDouble(line.StartPoint.Z);
				//End Point z DD 31 Present only if “Z’s are zero bit” is 0, use 30 value for default.
				this._writer.WriteBitDoubleWithDefault(line.EndPoint.Z, line.StartPoint.Z);
			}
		}

		//Common:
		//Thickness BT 39
		this._writer.WriteBitThickness(line.Thickness);
		//Extrusion BE 210
		this._writer.WriteBitExtrusion(line.Normal);
	}

	private void writeLoftedSurface(LoftedSurface loftedSurface)
	{
		this.writeSurface(loftedSurface);

		this.writeMatrix4(loftedSurface.LoftTransform);

		this._writer.WriteBitShort((short)loftedSurface.CrossSections.Count);
		this._writer.WriteBitShort((short)loftedSurface.Guides.Count);

		this._writer.WriteBit(loftedSurface.Path != null);

		this._writer.WriteBitDouble(loftedSurface.StartDraftAngle);
		this._writer.WriteBitDouble(loftedSurface.EndDraftAngle);
		this._writer.WriteBitDouble(loftedSurface.StartDraftMagnitude);
		this._writer.WriteBitDouble(loftedSurface.EndDraftMagnitude);
		this._writer.WriteBit(loftedSurface.ArcLengthParameterization);
		this._writer.WriteBit(loftedSurface.NoTwist);
		this._writer.WriteBit(loftedSurface.AlignDirection);
		this._writer.WriteBit(loftedSurface.SimpleSurfaces);
		this._writer.WriteBit(loftedSurface.ClosedSurfaces);
		this._writer.WriteBit(loftedSurface.IsSolid);
		this._writer.WriteBit(loftedSurface.RuledSurface);
		this._writer.WriteBit(loftedSurface.VirtualGuide);
		this._writer.WriteBitShort((short)loftedSurface.PlaneNormalLofting);

		foreach (LoftedSurface.Profile cross in loftedSurface.CrossSections)
		{
			this.writeLoftedSurfaceProfile(cross);
		}

		foreach (LoftedSurface.Profile guide in loftedSurface.Guides)
		{
			this.writeLoftedSurfaceProfile(guide);
		}

		if (loftedSurface.Path != null)
		{
			this.writeLoftedSurfaceProfile(loftedSurface.Path);
		}
	}

	private void writeLoftedSurfaceProfile(LoftedSurface.Profile profile)
	{
		this.writeSurfaceEntityData(profile.ClassId, profile.BinaryData);
	}

	private void writeLwPolyline(LwPolyline lwPolyline)
	{
		bool nbulges = false;
		bool ndiffwidth = false;
		bool writeIds = this.R2010Plus && lwPolyline.Vertices.Any(vertex => vertex.Id != 0);
		foreach (LwPolyline.Vertex item in lwPolyline.Vertices)
		{
			if (!nbulges && item.Bulge != 0.0)
			{
				nbulges = true;
			}
			if (!ndiffwidth && (item.StartWidth != 0.0 || item.EndWidth != 0.0))
			{
				ndiffwidth = true;
			}
		}

		short flags = 0;

		if (lwPolyline.Flags.HasFlag(LwPolylineFlags.Plinegen))
		{
			flags = (short)(flags | 0x100);
		}

		if (lwPolyline.Flags.HasFlag(LwPolylineFlags.Closed))
		{
			flags = (short)(flags | 0x200);
		}

		if (lwPolyline.ConstantWidth != 0.0)
		{
			flags = (short)(flags | 0x4);
		}

		if (lwPolyline.Elevation != 0.0)
		{
			flags = (short)(flags | 0x8);
		}

		if (lwPolyline.Thickness != 0.0)
		{
			flags = (short)(flags | 2);
		}

		if (lwPolyline.Normal != XYZ.AxisZ)
		{
			flags = (short)(flags | 1);
		}

		if (nbulges)
		{
			flags = (short)(flags | 0x10);
		}
		if (writeIds)
		{
			flags |= 0x400;
		}
		if (ndiffwidth)
		{
			flags = (short)(flags | 0x20);
		}

		//B : bytes containing the LWPOLYLINE entity data.
		//This excludes the common entity data.
		//More specifically: it starts at the LWPOLYLINE flags (BS), and ends with the width array (BD).
		this._writer.WriteBitShort(flags);

		if (lwPolyline.ConstantWidth != 0.0)
		{
			this._writer.WriteBitDouble(lwPolyline.ConstantWidth);
		}
		if (lwPolyline.Elevation != 0.0)
		{
			this._writer.WriteBitDouble(lwPolyline.Elevation);
		}
		if (lwPolyline.Thickness != 0.0)
		{
			this._writer.WriteBitDouble(lwPolyline.Thickness);
		}
		if (lwPolyline.Normal != XYZ.AxisZ)
		{
			this._writer.Write3BitDouble(lwPolyline.Normal);
		}

		this._writer.WriteBitLong(lwPolyline.Vertices.Count);

		if (nbulges)
		{
			this._writer.WriteBitLong(lwPolyline.Vertices.Count);
		}

		if (writeIds)
		{
			this._writer.WriteBitLong(lwPolyline.Vertices.Count);
		}

		if (ndiffwidth)
		{
			this._writer.WriteBitLong(lwPolyline.Vertices.Count);
		}

		if (this.R13_14Only)
		{
			for (int i = 0; i < lwPolyline.Vertices.Count; i++)
			{
				this._writer.Write2RawDouble(lwPolyline.Vertices[i].Location);
			}
		}

		if (this.R2000Plus && lwPolyline.Vertices.Count > 0)
		{
			LwPolyline.Vertex last = lwPolyline.Vertices[0];
			this._writer.Write2RawDouble(last.Location);
			for (int j = 1; j < lwPolyline.Vertices.Count; j++)
			{
				LwPolyline.Vertex curr = lwPolyline.Vertices[j];
				this._writer.Write2BitDoubleWithDefault(curr.Location, last.Location);
				last = curr;
			}
		}

		if (nbulges)
		{
			for (int k = 0; k < lwPolyline.Vertices.Count; k++)
			{
				this._writer.WriteBitDouble(lwPolyline.Vertices[k].Bulge);
			}
		}

		if (writeIds)
		{
			foreach (LwPolyline.Vertex vertex in lwPolyline.Vertices)
			{
				this._writer.WriteBitLong(vertex.Id);
			}
		}

		if (ndiffwidth)
		{
			for (int l = 0; l < lwPolyline.Vertices.Count; l++)
			{
				this._writer.WriteBitDouble(lwPolyline.Vertices[l].StartWidth);
				this._writer.WriteBitDouble(lwPolyline.Vertices[l].EndWidth);
			}
		}
	}

	private void writeMatrix4(Matrix4 matrix)
	{
		this._writer.WriteBitDouble(matrix.M00);
		this._writer.WriteBitDouble(matrix.M01);
		this._writer.WriteBitDouble(matrix.M02);
		this._writer.WriteBitDouble(matrix.M03);
		this._writer.WriteBitDouble(matrix.M10);
		this._writer.WriteBitDouble(matrix.M11);
		this._writer.WriteBitDouble(matrix.M12);
		this._writer.WriteBitDouble(matrix.M13);
		this._writer.WriteBitDouble(matrix.M20);
		this._writer.WriteBitDouble(matrix.M21);
		this._writer.WriteBitDouble(matrix.M22);
		this._writer.WriteBitDouble(matrix.M23);
		this._writer.WriteBitDouble(matrix.M30);
		this._writer.WriteBitDouble(matrix.M31);
		this._writer.WriteBitDouble(matrix.M32);
		this._writer.WriteBitDouble(matrix.M33);
	}

	private void writeMesh(Mesh mesh)
	{
		//71 BS Version
		this._writer.WriteBitShort(mesh.Version);
		//72 BS BlendCrease
		this._writer.WriteBit(mesh.BlendCrease);
		//91 BL SubdivisionLevel
		this._writer.WriteBitLong(mesh.SubdivisionLevel);

		//92 BL nvertices
		this._writer.WriteBitLong(mesh.Vertices.Count);
		foreach (var vertex in mesh.Vertices)
		{
			//10 3BD vertice
			this._writer.Write3BitDouble(vertex);
		}

		//Faces
		var nfaces = mesh.Faces.Sum(f => 1 + f.Length);
		this._writer.WriteBitLong(nfaces);

		foreach (var face in mesh.Faces)
		{
			this._writer.WriteBitLong(face.Length);
			foreach (int index in face)
			{
				this._writer.WriteBitLong(index);
			}
		}

		//Edges
		this._writer.WriteBitLong(mesh.Edges.Count);
		foreach (var edge in mesh.Edges)
		{
			this._writer.WriteBitLong(edge.Start);
			this._writer.WriteBitLong(edge.End);
		}

		//Crease
		this._writer.WriteBitLong(mesh.Edges.Count);
		foreach (var edge in mesh.Edges)
		{
			if (edge.Crease.HasValue)
			{
				this._writer.WriteBitDouble(edge.Crease.Value);
			}
			else
			{
				this._writer.WriteBitDouble(0);
			}
		}

		//TODO: investigate last value in mesh
		//Seen in all meshes, not sure but I think is the override option for meshes
		this._writer.WriteBitLong(0);
	}

	private void writeMLine(MLine mline)
	{
		//Scale BD 40
		this._writer.WriteBitDouble(mline.ScaleFactor);
		//Just EC top (0), bottom(2), or center(1)
		this._writer.WriteByte((byte)mline.Justification);
		//Base point 3BD 10
		this._writer.Write3BitDouble(mline.StartPoint);
		//Extrusion 3BD 210 etc.
		this._writer.Write3BitDouble(mline.Normal);

		//Openclosed BS open (1), closed(3)
		this._writer.WriteBitShort((short)(mline.Flags.HasFlag(MLineFlags.Closed) ? 3 : 1));

		int nlines = 0;
		if (mline.Vertices.Count > 0)
		{
			nlines = mline.Vertices.First().Segments.Count;
		}
		//Linesinstyle RC 73
		this._writer.WriteByte((byte)nlines);

		//Numverts BS 72
		this._writer.WriteBitShort((short)mline.Vertices.Count);

		foreach (var v in mline.Vertices)
		{
			//vertex 3BD
			this._writer.Write3BitDouble(v.Position);
			//vertex direction 3BD
			this._writer.Write3BitDouble(v.Direction);
			//miter direction 3BD
			this._writer.Write3BitDouble(v.Miter);

			// All the Vertices must have the same number of segments
			for (int i = 0; i < nlines; i++)
			{
				var element = v.Segments[i];

				//numsegparms BS
				this._writer.WriteBitShort((short)element.Parameters.Count);
				foreach (double p in element.Parameters)
				{
					//segparm BD segment parameter
					this._writer.WriteBitDouble(p);
				}

				//numareafillparms BS
				this._writer.WriteBitShort((short)element.AreaFillParameters.Count);
				foreach (double afp in element.AreaFillParameters)
				{
					//areafillparm BD area fill parameter
					this._writer.WriteBitDouble(afp);
				}
			}
		}

		//H mline style oject handle (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mline.Style);
	}

	private void writeModelerGeometry(ModelerGeometry geometry)
	{
		bool hasAcisData = geometry.AcisData != null && geometry.AcisData.Length > 0;

		//Chapter 24 - Info
		if (!this.R2013Plus)
		{
			//ACIS Empty bit B X If 1, then no data follows
			this._writer.WriteBit(!hasAcisData);

			if (hasAcisData)
			{
				this.writeModelerGeometryData(geometry, geometry.AcisData);
			}
		}

		//Common:
		//Wireframe data present B X True if wireframe data is present
		this._writer.WriteBit(geometry.HasWireframeData);
		if (geometry.HasWireframeData)
		{
			//Point present B X If true, following point is present, otherwise assume 0,0,0 for point
			if (geometry.Point.IsZero())
			{
				this._writer.WriteBit(false);
			}
			else
			{
				this._writer.WriteBit(true);
				//Point 3BD X Present if above bit is 1.
				this._writer.Write3BitDouble(geometry.Point);
			}

			//Num IsoLines BL X
			this._writer.WriteBitLong(geometry.Wires.Count);
			//IsoLines present B X If true, isoline data is present.
			this._writer.WriteBit(geometry.Wires.Any());
			if (geometry.Wires.Any())
			{
				//Num Wires BL X Number of ISO lines that follow.
				this._writer.WriteBitLong(geometry.Wires.Count);
				foreach (ModelerGeometry.Wire wire in geometry.Wires)
				{
					this.writeWire(wire);
				}
			}

			//Num. silhouettes BL X
			this._writer.WriteBitLong(geometry.Silhouettes.Count);
			foreach (ModelerGeometry.Silhouette silhouette in geometry.Silhouettes)
			{
				//VP id BL X
				if (this.R2010Plus)
				{
					this._writer.WriteBitLongLong(silhouette.ViewportId);
				}
				else
				{
					this._writer.WriteBitLong((int)silhouette.ViewportId);
				}

				//VP Target 3BD X
				this._writer.Write3BitDouble(silhouette.ViewportTarget);
				//VP dir. From target 3BD X
				this._writer.Write3BitDouble(silhouette.ViewportDirectionFromTarget);
				//VP up dir. 3BD X
				this._writer.Write3BitDouble(silhouette.ViewportUpDirection);
				//VP perspective B X
				this._writer.WriteBit(silhouette.ViewportPerspective);

				//IsoLines present B X If true, isoline data is present.
				this._writer.WriteBit(silhouette.Wires.Any());
				if (silhouette.Wires.Any())
				{
					//Num Wires BL X
					this._writer.WriteBitLong(silhouette.Wires.Count);
					foreach (ModelerGeometry.Wire wire in silhouette.Wires)
					{
						this.writeWire(wire);
					}
				}
			}

			//ACIS Empty bit B X Normally 1. If 0, then acis data follows.
			if (geometry.WireframeAcisData != null && geometry.WireframeAcisData.Length > 0)
			{
				this._writer.WriteBit(false);
				this.writeModelerGeometryData(geometry, geometry.WireframeAcisData);
			}
			else
			{
				this._writer.WriteBit(true);
			}
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//Unknown BL
			this._writer.WriteBitLong(0);
		}

		if (this.R2013Plus)
		{
			//290
			this._writer.WriteBit(geometry.Guid != System.Guid.Empty);
			this.writeGuid(geometry.Guid);
			this._writer.WriteBitLong(0);
		}
	}

	private void writeModelerGeometryData(ModelerGeometry geometry, byte[] data)
	{
		//Version 2 carries binary SAB as is; SAT text (R2000 and older sources) must stay in the version 1 container
		//(mirrored text chunks), also in R2004+ files: raw SAT text in version 2 makes AutoCAD discard the solid ("errors found").
		short version = (short)(this._version <= ACadVersion.AC1015 || !AcisEncryption.IsBinary(data) ? 1 : 2);

		//Unknown bit B X
		this._writer.WriteBit(version == 1);

		//Version BS Can be 1 or 2.
		this._writer.WriteBitShort(version);

		switch (version)
		{
			case 1:
				this.writeChunks(new MemoryStream(AcisEncryption.Encode(data)));
				break;
			case 2:
				this._writer.WriteBytes(data);
				break;
		}
	}

	private void writeMText(MText mtext)
	{
		//Insertion pt3 BD 10 First picked point. (Location relative to text depends on attachment point (71).)
		this._writer.Write3BitDouble(mtext.InsertPoint);
		//Extrusion 3BD 210 Undocumented; appears in DXF and entget, but ACAD doesn't even bother to adjust it to unit length.
		this._writer.Write3BitDouble(mtext.Normal);
		//X-axis dir 3BD 11 Apparently the text x-axis vector. (Why not just a rotation?) ACAD maintains it as a unit vector.
		this._writer.Write3BitDouble(mtext.AlignmentPoint);
		//Rect width BD 41 Reference rectangle width (width picked by the user).
		this._writer.WriteBitDouble(mtext.RectangleWidth);

		//R2007+:
		if (this.R2007Plus)
		{
			//Rect height BD 46 Reference rectangle height.
			this._writer.WriteBitDouble(mtext.RectangleHeight);
		}

		//Common:
		//Text height BD 40 Undocumented
		this._writer.WriteBitDouble(mtext.Height);
		//Attachment BS 71 Similar to justification; see DXF doc
		this._writer.WriteBitShort((short)mtext.AttachmentPoint);
		//Drawing dir BS 72 Left to right, etc.; see DXF doc
		this._writer.WriteBitShort((short)mtext.DrawingDirection);

		//Extents ht BD ---Undocumented and not present in DXF or entget
		this._writer.WriteBitDouble(0);
		//Extents wid BD ---Undocumented and not present in DXF or entget
		this._writer.WriteBitDouble(0);

		//Text TV 1 All text in one long string
		this._writer.WriteVariableText(mtext.Value);

		//H 7 STYLE (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, mtext.Style);

		//R2000+:
		if (this.R2000Plus)
		{
			//Linespacing Style BS 73
			this._writer.WriteBitShort((short)mtext.LineSpacingStyle);
			//Linespacing Factor BD 44
			this._writer.WriteBitDouble(mtext.LineSpacing);
			//Unknown bit B
			this._writer.WriteBit(false);
		}

		//R2004+:
		if (this.R2004Plus)
		{
			//Background flags BL 90 0 = no background, 1 = background fill, 2 = background fill with drawing fill color, 0x10 = text frame (R2018+)
			this._writer.WriteBitLong((int)mtext.BackgroundFillFlags);

			//background flags has bit 0x01 set, or in case of R2018 bit 0x10:
			if ((mtext.BackgroundFillFlags & BackgroundFillFlags.UseBackgroundFillColor)
				!= BackgroundFillFlags.None
				|| this._version > ACadVersion.AC1027
				&& (mtext.BackgroundFillFlags & BackgroundFillFlags.TextFrame) > 0)
			{
				//Background scale factor	BL 45 default = 1.5
				this._writer.WriteBitDouble(mtext.BackgroundScale);
				//Background color CMC 63
				this._writer.WriteCmColor(mtext.BackgroundColor);
				//Background transparency BL 441
				this._writer.WriteBitLong(mtext.BackgroundTransparency.Value);
			}
		}

		//R2018+
		if (!this.R2018Plus)
		{
			return;
		}

		//Is NOT annotative B
		this._writer.WriteBit(!mtext.IsAnnotative);

		//IF MTEXT is not annotative
		if (mtext.IsAnnotative)
		{
			return;
		}

		//Version BS Default 0
		this._writer.WriteBitShort(4);
		//Default flag B Default true
		this._writer.WriteBit(true);

		//BEGIN REDUNDANT FIELDS(see above for descriptions)
		//Registered application H Hard pointer
		this._writer.HandleReference(DwgReferenceType.HardPointer, null);

		//Attachment point BL
		this._writer.WriteBitLong((int)mtext.AttachmentPoint);
		//X - axis dir 3BD 10
		this._writer.Write3BitDouble(mtext.AlignmentPoint);
		//Insertion point 3BD 11
		this._writer.Write3BitDouble(mtext.InsertPoint);
		//Rect width BD 40
		this._writer.WriteBitDouble(mtext.RectangleWidth);
		//Rect height BD 41 -> wrong code, should be 46, undocumented
		this._writer.WriteBitDouble(mtext.RectangleHeight);
		//Extents width BD 42
		this._writer.WriteBitDouble(mtext.HorizontalWidth);
		//Extents height BD 43
		this._writer.WriteBitDouble(mtext.VerticalHeight);
		//END REDUNDANT FIELDS

		//Column type BS 71 0 = No columns, 1 = static columns, 2 = dynamic columns
		this._writer.WriteBitShort((short)mtext.ColumnData.ColumnType);

		//IF Has Columns data(column type is not 0)
		if (mtext.ColumnData.ColumnType != ColumnType.NoColumns)
		{
			//Column height count BL 72
			this._writer.WriteBitLong(mtext.ColumnData.ColumnCount);
			//Columnn width BD 44
			this._writer.WriteBitDouble(mtext.ColumnData.Width);
			//Gutter BD 45
			this._writer.WriteBitDouble(mtext.ColumnData.Gutter);
			//Auto height? B 73
			this._writer.WriteBit(mtext.ColumnData.AutoHeight);
			//Flow reversed? B 74
			this._writer.WriteBit(mtext.ColumnData.FlowReversed);

			//IF not auto height and column type is dynamic columns
			if (!mtext.ColumnData.AutoHeight && mtext.ColumnData.ColumnType == ColumnType.DynamicColumns)
			{
				foreach (double h in mtext.ColumnData.Heights)
				{
					//Column height BD 46
					this._writer.WriteBitDouble(h);
				}
			}
		}
	}

	private void writeMultiLeader(MultiLeader multiLeader)
	{
		if (this.R2010Plus)
		{
			//	270 Version, expected to be 2
			this._writer.WriteBitShort(2);
		}

		this.writeMultiLeaderAnnotContextSubObject(multiLeader.ContextData);

		//	Multileader Common data
		//	340 Leader StyleId (handle)
		this._writer.HandleReference(DwgReferenceType.HardPointer, multiLeader.Style);
		//	90  Property Override Flags (int32)
		this._writer.WriteBitLong((int)multiLeader.PropertyOverrideFlags);
		//	170 LeaderLineType (short)
		this._writer.WriteBitShort((short)multiLeader.PathType);
		//	91  Leader LineColor (Color)
		this._writer.WriteCmColor(multiLeader.LineColor);
		//	341 LeaderLineTypeID (handle/LineType)
		this._writer.HandleReference(DwgReferenceType.HardPointer, multiLeader.LeaderLineType);
		//	171 LeaderLine Weight
		this._writer.WriteBitLong((short)multiLeader.LeaderLineWeight);

		//  290 Enable Landing
		this._writer.WriteBit(multiLeader.EnableLanding);
		//  291 Enable Dogleg
		this._writer.WriteBit(multiLeader.EnableDogleg);

		//  41  Dogleg Length / Landing distance
		this._writer.WriteBitDouble(multiLeader.LandingDistance);
		//  342 Arrowhead ID
		this._writer.HandleReference(DwgReferenceType.HardPointer, multiLeader.Arrowhead);
		//template.ArrowheadHandle = this.handleReference();
		//  42  Arrowhead Size
		this._writer.WriteBitDouble(multiLeader.ArrowheadSize);
		//  172 Content Type
		this._writer.WriteBitShort((short)multiLeader.ContentType);
		//  343 Text Style ID (handle/TextStyle)
		this._writer.HandleReference(DwgReferenceType.HardPointer, multiLeader.TextStyle); //	Hard/soft??
																						   //  173 Text Left Attachment Type
		this._writer.WriteBitShort((short)multiLeader.TextLeftAttachment);
		//  95  Text Right Attachement Type
		this._writer.WriteBitShort((short)multiLeader.TextRightAttachment);
		//  174 Text Angle Type
		this._writer.WriteBitShort((short)multiLeader.TextAngle);
		//  175 Text Alignment Type
		this._writer.WriteBitShort((short)multiLeader.TextAlignment);
		//  92  Text Color
		this._writer.WriteCmColor(multiLeader.TextColor);
		//  292 Enable Frame Text
		this._writer.WriteBit(multiLeader.TextFrame);
		//  344 Block Content ID
		this._writer.HandleReference(DwgReferenceType.HardPointer, multiLeader.BlockContent); //	Hard/soft??
																							  //  93  Block Content Color
		this._writer.WriteCmColor(multiLeader.BlockContentColor);
		//  10  Block Content Scale
		this._writer.Write3BitDouble(multiLeader.BlockContentScale);
		//  43  Block Content Rotation
		this._writer.WriteBitDouble(multiLeader.BlockContentRotation);
		//  176 Block Content Connection Type
		this._writer.WriteBitShort((short)multiLeader.BlockContentConnection);
		//  293 Enable Annotation Scale/Is annotative
		this._writer.WriteBit(multiLeader.EnableAnnotationScale);

		//	R2007pre not supported
		if (this.R2007Pre)
		{
			//	BL number of arrow  heads
			this._writer.WriteBitLong(0);
			//for (int ah = 0; ah < arrowHeadCount; ah++)
			//{
			//	//	//  DXF:	94  BL Arrowhead Index (DXF)
			//	//	//	ODA:	94 B Is Default
			//	//	int arrowheadIndex = _objectReader.ReadBitLong();
			//	bool isDefault = this._objectReader.ReadBit();

			//	//  345 Arrowhead ID
			//	template.ArrowheadHandles.Add(this.handleReference(), isDefault);
			//}
		}

		//	BL Number of Block Labels
		int blockLabelCount = multiLeader.BlockAttributes.Count;
		this._writer.WriteBitLong(blockLabelCount);
		for (int bl = 0; bl < blockLabelCount; bl++)
		{
			//  330 Block Attribute definition handle (hard pointer)
			MultiLeader.BlockAttribute blockAttribute = multiLeader.BlockAttributes[bl];
			this._writer.HandleReference(DwgReferenceType.HardPointer, blockAttribute.AttributeDefinition);
			//  302 Block Attribute Text String
			this._writer.WriteVariableText(blockAttribute.Text);
			//  177 Block Attribute Index
			this._writer.WriteBitShort(blockAttribute.Index);
			//  44  Block Attribute Width
			this._writer.WriteBitDouble(blockAttribute.Width);
		}

		//  294 Text Direction Negative
		this._writer.WriteBit(multiLeader.TextDirectionNegative);
		//  178 Text Align in IPE
		this._writer.WriteBitShort(multiLeader.TextAligninIPE);
		//  179 Text Attachment Point
		this._writer.WriteBitShort((short)multiLeader.TextAttachmentPoint);
		//	45	BD	ScaleFactor
		this._writer.WriteBitDouble(multiLeader.ScaleFactor);

		if (this.R2010Plus)
		{
			//  271 Text attachment direction for MText contents
			this._writer.WriteBitShort((short)multiLeader.TextAttachmentDirection);
			//  272 Bottom text attachment direction (sequence my be interchanged)
			this._writer.WriteBitShort((short)multiLeader.TextBottomAttachment);
			//  273 Top text attachment direction
			this._writer.WriteBitShort((short)multiLeader.TextTopAttachment);
		}

		if (this.R2013Plus)
		{
			//	295 Leader extended to text
			this._writer.WriteBit(multiLeader.ExtendedToText);
		}
	}

	private void writeMultiLeaderAnnotContextSubObject(MultiLeaderObjectContextData annotContext)
	{
		int leaderRootCount = annotContext.LeaderRoots.Count;

		//	BL	-	Number of leader roots
		this._writer.WriteBitLong(leaderRootCount);
		for (int i = 0; i < leaderRootCount; i++)
		{
			this.writeLeaderRoot(annotContext.LeaderRoots[i]);
		}

		//	Common
		//	BD	40	Overall scale
		this._writer.WriteBitDouble(annotContext.ScaleFactor);
		//	3BD	10	Content base point
		this._writer.Write3BitDouble(annotContext.ContentBasePoint);
		//	BD	41	Text height
		this._writer.WriteBitDouble(annotContext.TextHeight);
		//	BD	140	Arrow head size
		this._writer.WriteBitDouble(annotContext.ArrowheadSize);
		//  BD	145	Landing gap
		this._writer.WriteBitDouble(annotContext.LandingGap);
		//	BS	174	Style left text attachment type. See also MLEADER style left text attachment type for values. Relevant if mleader attachment direction is horizontal.
		this._writer.WriteBitShort((short)annotContext.TextLeftAttachment);
		//	BS	175	Style right text attachment type. See also MLEADER style left text attachment type for values. Relevant if mleader attachment direction is horizontal.
		this._writer.WriteBitShort((short)annotContext.TextRightAttachment);
		//	BS	176	Text align type (0 = left, 1 = center, 2 = right)
		this._writer.WriteBitShort((short)annotContext.TextAlignment);
		//	BS	177	Attachment type (0 = content extents, 1 = insertion point).
		this._writer.WriteBitShort((short)annotContext.BlockContentConnection);
		//	B	290	Has text contents
		this._writer.WriteBit(annotContext.HasTextContents);
		if (annotContext.HasTextContents)
		{
			//	TV	304	Text label
			this._writer.WriteVariableText(annotContext.TextLabel);
			//	3BD	11	Normal vector
			this._writer.Write3BitDouble(annotContext.TextNormal);
			//	H	340	Text style handle (hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, annotContext.TextStyle);
			//	3BD	12	Location
			this._writer.Write3BitDouble(annotContext.TextLocation);
			//	3BD	13	Direction
			this._writer.Write3BitDouble(annotContext.Direction);
			//	BD	42	Rotation (radians)
			this._writer.WriteBitDouble(annotContext.TextRotation);
			//	BD	43	Boundary width
			this._writer.WriteBitDouble(annotContext.BoundaryWidth);
			//	BD	44	Boundary height
			this._writer.WriteBitDouble(annotContext.BoundaryHeight);
			//	BD	45	Line spacing factor
			this._writer.WriteBitDouble(annotContext.LineSpacingFactor);
			//	BS	170	Line spacing style (1 = at least, 2 = exactly)
			this._writer.WriteBitShort((short)annotContext.LineSpacing);
			//	CMC	90	Text color
			this._writer.WriteCmColor(annotContext.TextColor);
			//	BS	171	Alignment (1 = left, 2 = center, 3 = right)
			this._writer.WriteBitShort((short)annotContext.TextAttachmentPoint);
			//	BS	172	Flow direction (1 = horizontal, 3 = vertical, 6 = by style)
			this._writer.WriteBitShort((short)annotContext.FlowDirection);
			//	CMC	91	Background fill color
			this._writer.WriteCmColor(annotContext.BackgroundFillColor);
			//	BD	141	Background scale factor
			this._writer.WriteBitDouble(annotContext.BackgroundScaleFactor);
			//	BL	92	Background transparency
			this._writer.WriteBitLong(annotContext.BackgroundTransparency);
			//	B	291	Is background fill enabled
			this._writer.WriteBit(annotContext.BackgroundFillEnabled);
			//	B	292	Is background mask fill on
			this._writer.WriteBit(annotContext.BackgroundMaskFillOn);
			//	BS	173	Column type (ODA writes 0), *TODO: what meaning for values?
			this._writer.WriteBitShort(annotContext.ColumnType);
			//	B	293	Is text height automatic?
			this._writer.WriteBit(annotContext.TextHeightAutomatic);
			//	BD	142	Column width
			this._writer.WriteBitDouble(annotContext.ColumnWidth);
			//	BD	143	Column gutter
			this._writer.WriteBitDouble(annotContext.ColumnGutter);
			//	B	294	Column flow reversed
			this._writer.WriteBit(annotContext.ColumnFlowReversed);

			//	Column sizes
			//  BD	144	Column size
			int columnSizesCount = annotContext.ColumnSizes.Count;
			this._writer.WriteBitLong(columnSizesCount);
			for (int i = 0; i < columnSizesCount; i++)
			{
				this._writer.WriteBitDouble(annotContext.ColumnSizes[i]);
			}

			//	B	295	Word break
			this._writer.WriteBit(annotContext.WordBreak);
			//	B	Unknown
			this._writer.WriteBit(false);
		}
		else
		{
			//B	296	Has contents block
			this._writer.WriteBit(annotContext.HasContentsBlock);

			//IF Has contents block
			if (annotContext.HasContentsBlock)
			{
				//	H	341	AcDbBlockTableRecord handle (soft pointer)
				this._writer.HandleReference(DwgReferenceType.SoftPointer, annotContext.BlockContent);
				//	3BD	14	Normal vector
				this._writer.Write3BitDouble(annotContext.BlockContentNormal);
				//	3BD	15	Location
				this._writer.Write3BitDouble(annotContext.BlockContentLocation);
				//	3BD	16	Scale vector
				this._writer.Write3BitDouble(annotContext.BlockContentScale);
				//	BD	46	Rotation (radians)
				this._writer.WriteBitDouble(annotContext.BlockContentRotation);
				//  CMC	93	Block color
				this._writer.WriteCmColor(annotContext.BlockContentColor);
				//	BD (16)	47	16 doubles containing the complete transformation
				//	matrix. Order of transformation is:
				//	- Rotation,
				//	- OCS to WCS (using normal vector),
				//	- Scaling (using scale vector)
				//	- Translation (using location)
				var m4 = annotContext.TransformationMatrix;
				this._writer.WriteBitDouble(m4.M00);
				this._writer.WriteBitDouble(m4.M10);
				this._writer.WriteBitDouble(m4.M20);
				this._writer.WriteBitDouble(m4.M30);

				this._writer.WriteBitDouble(m4.M01);
				this._writer.WriteBitDouble(m4.M11);
				this._writer.WriteBitDouble(m4.M21);
				this._writer.WriteBitDouble(m4.M31);

				this._writer.WriteBitDouble(m4.M02);
				this._writer.WriteBitDouble(m4.M12);
				this._writer.WriteBitDouble(m4.M22);
				this._writer.WriteBitDouble(m4.M32);

				this._writer.WriteBitDouble(m4.M03);
				this._writer.WriteBitDouble(m4.M13);
				this._writer.WriteBitDouble(m4.M23);
				this._writer.WriteBitDouble(m4.M33);
			}
		}
		//END IF Has contents block
		//END IF Has text contents

		//	3BD	110	Base point
		this._writer.Write3BitDouble(annotContext.BasePoint);
		//	3BD	111	Base direction
		this._writer.Write3BitDouble(annotContext.BaseDirection);
		//	3BD	112	Base vertical
		this._writer.Write3BitDouble(annotContext.BaseVertical);
		//	B	297	Is normal reversed?
		this._writer.WriteBit(annotContext.NormalReversed);

		if (this.R2010Plus)
		{
			//	BS	273	Style top attachment
			this._writer.WriteBitShort((short)annotContext.TextTopAttachment);
			//	BS	272	Style bottom attachment
			this._writer.WriteBitShort((short)annotContext.TextBottomAttachment);
		}
	}

	private void writeOle2Frame(Ole2Frame ole2Frame)
	{
		//Flags BS 70
		this._writer.WriteBitShort(ole2Frame.Version);

		//R2000 +:
		if (this.R2000Plus)
		{
			//Mode BS
			this._writer.WriteBitShort(0);
		}

		//Common:
		//Data Length BL-- Bit - pair - coded long giving the length of the data
		this._writer.WriteBitLong(ole2Frame.BinaryData.Length);
		this._writer.WriteBytes(ole2Frame.BinaryData);

		//R2000 +:
		if (this.R2000Plus)
		{
			//Mode BS
			this._writer.WriteByte(3);
		}
	}

	private void writePdfUnderlay(PdfUnderlay underlay)
	{
		this._writer.Write3BitDouble(underlay.Normal);

		this._writer.Write3BitDouble(underlay.InsertPoint);

		this._writer.WriteBitDouble(underlay.Rotation);

		this._writer.WriteBitDouble(underlay.XScale);
		this._writer.WriteBitDouble(underlay.YScale);
		this._writer.WriteBitDouble(underlay.ZScale);

		this._writer.WriteByte((byte)underlay.Flags);

		this._writer.WriteByte(underlay.Contrast);
		this._writer.WriteByte(underlay.Fade);

		this._writer.HandleReference(DwgReferenceType.HardPointer, underlay.Definition);

		this._writer.WriteBitLong(underlay.ClipBoundaryVertices.Count);
		foreach (var v in underlay.ClipBoundaryVertices)
		{
			this._writer.Write2RawDouble(v);
		}
	}

	private void writePoint(Point point)
	{
		//Point 3BD 10
		this._writer.Write3BitDouble(point.Location);
		//Thickness BT 39
		this._writer.WriteBitThickness(point.Thickness);
		//Extrusion BE 210
		this._writer.WriteBitExtrusion(point.Normal);
		//X - axis ang BD 50 See DXF documentation
		this._writer.WriteBitDouble(point.Rotation);
	}

	private void writePolyfaceMesh(PolyfaceMesh fm)
	{
		//Numverts BS 71 Number of vertices in the mesh.
		this._writer.WriteBitShort((short)fm.Vertices.Count);
		//Numfaces BS 72 Number of faces
		this._writer.WriteBitShort((short)fm.Faces.Count);

		//R2004 +:
		if (this.R2004Plus)
		{
			//Owned Object Count BL Number of objects owned by this object.
			this._writer.WriteBitLong(fm.Vertices.Count + fm.Faces.Count);
			foreach (var v in fm.Vertices)
			{
				//H[VERTEX(soft pointer)] Repeats “Owned Object Count” times.
				this._writer.HandleReference(DwgReferenceType.SoftPointer, v);
			}
			foreach (var f in fm.Faces)
			{
				this._writer.HandleReference(DwgReferenceType.SoftPointer, f);
			}
		}

		//R13 - R2000:
		if (this.R13_15Only)
		{
			List<CadObject> child = new List<CadObject>(fm.Vertices);
			child.AddRange(fm.Faces);

			CadObject first = child.FirstOrDefault();
			CadObject last = child.LastOrDefault();

			//H first VERTEX(soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, first);
			//H last VERTEX(soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, last);
		}

		//Common:
		//H SEQEND(hard owner)
		this._writer.HandleReference(DwgReferenceType.HardOwnership, fm.Vertices.Seqend);
	}

	private void writePolygonMesh(PolygonMesh pline)
	{
		//Flags BS 70
		this._writer.WriteBitShort((short)pline.Flags);
		//Curve type BS 75 Curve and smooth surface type.
		this._writer.WriteBitShort((short)pline.SmoothSurface);
		//M vert count BS 71 M vertex count
		this._writer.WriteBitShort(pline.MVertexCount);
		//N vert count BS 72 N vertex count
		this._writer.WriteBitShort(pline.NVertexCount);
		//M density BS 73 M vertex count
		this._writer.WriteBitShort(pline.MSmoothSurfaceDensity);
		//N density BS 74 N vertex count
		this._writer.WriteBitShort(pline.NSmoothSurfaceDensity);

		//R13-R2000:
		if (this._version >= ACadVersion.AC1012 && this._version <= ACadVersion.AC1015)
		{
			//H first VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.FirstOrDefault());
			//H last VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.LastOrDefault());
		}

		//R2004+:
		if (this.R2004Plus)
		{
			//Owned Object Count BL Number of objects owned by this object.
			this._writer.WriteBitLong(pline.Vertices.Count);

			foreach (var vertex in pline.Vertices)
			{
				this._writer.HandleReference(DwgReferenceType.HardOwnership, vertex);
			}
		}

		//Common:
		//H SEQEND(hard owner)
		this._writer.HandleReference(DwgReferenceType.HardOwnership, pline.Vertices.Seqend);
	}

	private void writePolyline2D(Polyline2D pline)
	{
		//Flags BS 70
		this._writer.WriteBitShort((short)pline.Flags);
		//Curve type BS 75 Curve and smooth surface type.
		this._writer.WriteBitShort((short)pline.SmoothSurface);
		//Start width BD 40 Default start width
		this._writer.WriteBitDouble(pline.StartWidth);
		//End width BD 41 Default end width
		this._writer.WriteBitDouble(pline.EndWidth);
		//Thickness BT 39
		this._writer.WriteBitThickness(pline.Thickness);
		//Elevation BD 10 The 10-pt is (0,0,elev)
		this._writer.WriteBitDouble(pline.Elevation);
		//Extrusion BE 210
		this._writer.WriteBitExtrusion(pline.Normal);

		//R2004+:
		if (this.R2004Plus)
		{
			//Owned Object Count BL Number of objects owned by this object.
			this._writer.WriteBitLong(pline.Vertices.Count);
			foreach (var v in pline.Vertices)
			{
				this._writer.HandleReference(DwgReferenceType.HardOwnership, v);
			}
		}

		//R13-R2000:
		if (this._version >= ACadVersion.AC1012 && this._version <= ACadVersion.AC1015)
		{
			//H first VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.FirstOrDefault());
			//H last VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.LastOrDefault());
		}

		//Common:
		//H SEQEND(hard owner)
		this._writer.HandleReference(DwgReferenceType.HardOwnership, pline.Vertices.Seqend);
	}

	private void writePolyline3D(Polyline3D pline)
	{
		//Flags RC 70 NOT DIRECTLY THE 75. Bit-coded (76543210):
		//75 0 : Splined(75 value is 5)
		//1 : Splined(75 value is 6)
		byte smoothSurface = 0;
		switch (pline.SmoothSurface)
		{
			case SmoothSurfaceType.Quadratic:
				smoothSurface = 0b1;
				break;
			case SmoothSurfaceType.Cubic:
				smoothSurface = 0b10;
				break;
		}

		this._writer.WriteByte(smoothSurface);

		//Flags RC 70 NOT DIRECTLY THE 70. Bit-coded (76543210):
		//0 : Closed(70 bit 0(1))
		//(Set 70 bit 3(8) because this is a 3D POLYLINE.)
		this._writer.WriteByte((byte)(pline.Flags.HasFlag(PolylineFlags.ClosedPolylineOrClosedPolygonMeshInM) ? 1 : 0));

		//R2004+:
		if (this.R2004Plus)
		{
			//Owned Object Count BL Number of objects owned by this object.
			this._writer.WriteBitLong(pline.Vertices.Count);

			foreach (var vertex in pline.Vertices)
			{
				this._writer.HandleReference(DwgReferenceType.HardOwnership, vertex);
			}
		}

		//R13-R2000:
		if (this._version >= ACadVersion.AC1012 && this._version <= ACadVersion.AC1015)
		{
			//H first VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.FirstOrDefault());
			//H last VERTEX (soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, pline.Vertices.LastOrDefault());
		}

		//Common:
		//H SEQEND(hard owner)
		this._writer.HandleReference(DwgReferenceType.HardOwnership, pline.Vertices.Seqend);
	}

	private void writeProxyEntity(ProxyEntity proxy)
	{
		this._writer.WriteBitLong(proxy.ClassNumber);

		if (this.R2000Plus)
		{
			if (this._version > ACadVersion.AC1015)
			{
				//The string stream seems to contain the dxfsubclass
				this._writer.WriteVariableText(proxy.DxfClass != null
					? proxy.DxfClass.CppClassName : string.Empty);
			}

			//Before R2018:
			if (!this.R2018Plus)
			{
				//Object Drawing Format BL 95 This is a bitwise OR of the version and the
				//maintenance version, shifted 16 bits to the left.
				this._writer.WriteBitLong((int)proxy.Version | (proxy.MaintenanceVersion << 16));
			}
			//R2018+:
			else
			{
				//Version BL 71 The AutoCAD version of the object.
				this._writer.WriteBitLong((int)proxy.Version);
				//Maintenance version BL 97 The AutoCAD maintenance version of the object.
				this._writer.WriteBitLong((int)proxy.MaintenanceVersion);
			}

			//R2000 +:
			//Original Data Format B 70 0 for dwg, 1 for dxf
			this._writer.WriteBit(proxy.OriginalDataFormatDxf);
		}
		else
		{
			this._writer.WriteBitLong(proxy.DxfClass != null
				? proxy.DxfClass.ItemClassId : 0);
		}
	}

	private void writeRay(Ray ray)
	{
		//Point 3BD 10
		this._writer.Write3BitDouble(ray.StartPoint);
		//Vector 3BD 11
		this._writer.Write3BitDouble(ray.Direction);
	}

	private void writeRevolvedSurface(RevolvedSurface revolvedSurface)
	{
		this.writeSurface(revolvedSurface);

		this._writer.WriteBitDouble(revolvedSurface.DraftAngle);
		this._writer.WriteBitDouble(revolvedSurface.DraftStartDistance);
		this._writer.WriteBitDouble(revolvedSurface.DraftEndDistance);
		this._writer.WriteBitDouble(revolvedSurface.TwistAngle);
		this._writer.WriteBit(revolvedSurface.IsSolid);
		this._writer.WriteBit(revolvedSurface.IsCloseToAxis);

		this._writer.Write3BitDouble(revolvedSurface.AxisPoint);
		this._writer.Write3BitDouble(revolvedSurface.AxisVector);
		this.writeMatrix4(revolvedSurface.RevolveTransform);
		this._writer.WriteBitDouble(revolvedSurface.RevolveAngle);
		this._writer.WriteBitDouble(revolvedSurface.StartAngle);

		this.writeSurfaceEntityData(revolvedSurface.ClassId ?? 0, revolvedSurface.BinaryData);
	}

	private void writeSeqend(Seqend seqend)
	{
		//for empty list seqend is null
		if (seqend == null)
			return;

		//Seqend does not have links for AC1015 or before (causes errors)
		Entity prevHolder = this._prev;
		Entity nextHolder = this._next;
		this._prev = null;
		this._next = null;

		this.writeCommonEntityData(seqend);
		this.registerObject(seqend);

		this._prev = prevHolder;
		this._next = nextHolder;
	}

	private void writeShape(Shape shape)
	{
		//Ins pt 3BD 10
		this._writer.Write3BitDouble(shape.InsertionPoint);
		//Scale BD 40 Scale factor, default value 1.
		this._writer.WriteBitDouble(shape.Size);
		//Rotation BD 50 Rotation in radians, default value 0.
		this._writer.WriteBitDouble(shape.Rotation);
		//Width factor BD 41 Width factor, default value 1.
		this._writer.WriteBitDouble(shape.RelativeXScale);
		//Oblique BD 51 Oblique angle in radians, default value 0.
		this._writer.WriteBitDouble(shape.ObliqueAngle);
		//Thickness BD 39
		this._writer.WriteBitDouble(shape.Thickness);

		//Shapeno BS 2
		//This is the shape index.
		//In DXF the shape name is stored.
		//When reading from DXF, the shape is found by iterating over all the text styles
		//(SHAPEFILE, see paragraph 20.4.56) and when the text style contains a shape file,
		//iterating over all the shapes until the one with the matching name is found.
		this._writer.WriteBitShort((short)shape.ShapeIndex);

		//Extrusion 3BD 210
		this._writer.Write3BitDouble(shape.Normal);

		//H SHAPEFILE (hard pointer): the text style that holds the shape file
		this._writer.HandleReference(DwgReferenceType.HardPointer, shape.ShapeStyle);
	}

	private void writeSolid(Solid solid)
	{
		//Thickness BT 39
		this._writer.WriteBitThickness(solid.Thickness);

		//Elevation BD ---Z for 10 - 13.
		this._writer.WriteBitDouble((double)solid.FirstCorner.Z);

		//1st corner 2RD 10
		this._writer.WriteRawDouble(solid.FirstCorner.X);
		this._writer.WriteRawDouble(solid.FirstCorner.Y);
		//2nd corner 2RD 11
		this._writer.WriteRawDouble(solid.SecondCorner.X);
		this._writer.WriteRawDouble(solid.SecondCorner.Y);
		//3rd corner 2RD 12
		this._writer.WriteRawDouble(solid.ThirdCorner.X);
		this._writer.WriteRawDouble(solid.ThirdCorner.Y);
		//4th corner 2RD 13
		this._writer.WriteRawDouble(solid.FourthCorner.X);
		this._writer.WriteRawDouble(solid.FourthCorner.Y);

		//Extrusion BE 210
		this._writer.WriteBitExtrusion(solid.Normal);
	}

	private void writeSolid3D(Solid3D solid)
	{
		this.writeModelerGeometry(solid);

		//R2007 +:
		if (this.R2007Plus)
		{
			//H 350 History ID
			this._writer.HandleReference(DwgReferenceType.HardOwnership, null);
		}
	}

	private void writeSpline(Spline spline)
	{
		int scenario;
		//R2013+:
		if (this.R2013Plus)
		{
			//The scenario flag becomes 1 if the knot parameter is Custom or has no fit data, otherwise 2.
			if (spline.KnotParametrization == KnotParametrization.Custom || spline.FitPoints.Count == 0)
			{
				scenario = 1;
				//If scenario is 1, the spline flags must not have the UseKnotParameter bit set or the file will be corrupt
				spline.Flags1 &= ~SplineFlags1.UseKnotParameter;
			}
			else
			{
				scenario = 2;
				//If scenario is 2, the spline flags must have the MethodFitPoints and UseKnotParameter bits set or the file will be corrupt
				spline.Flags1 |= SplineFlags1.MethodFitPoints | SplineFlags1.UseKnotParameter;
			}

			this._writer.WriteBitLong(scenario);
			this._writer.WriteBitLong((int)spline.Flags1);
			this._writer.WriteBitLong((int)spline.KnotParametrization);
		}
		else
		{
			scenario = (spline.FitPoints.Count <= 0) ? 1 : 2;
			//Before R2013 a spline is stored either by control points (1) or by fit points (2). A non-chord fit spline can
			//only keep its shape by control points, but a spline read from R2013+ by fit points has none: writing scenario 1
			//then gives an empty, degenerate spline (AutoCAD reports the drawing as damaged).
			if (scenario == 2 && spline.KnotParametrization != 0
				&& spline.ControlPoints.Count > 0 && spline.Knots.Count > 0)
			{
				scenario = 1;
			}

			//Scenario BL a flag which is 2 for fitpts only, 1 for ctrlpts/knots.
			this._writer.WriteBitLong(scenario);
		}

		//Common:
		//Degree BL degree of this spline
		this._writer.WriteBitLong(spline.Degree);

		bool flag = spline.Weights.Count > 0;
		switch (scenario)
		{
			case 1:
				{
					//Rational B flag bit 2
					this._writer.WriteBit(spline.Flags.HasFlag(SplineFlags.Rational));
					//Closed B flag bit 0
					this._writer.WriteBit(spline.Flags.HasFlag(SplineFlags.Closed));
					//Periodic B flag bit 1
					this._writer.WriteBit(spline.Flags.HasFlag(SplineFlags.Periodic));

					//Knot tol BD 42
					this._writer.WriteBitDouble(spline.KnotTolerance);
					//Ctrl tol BD 43
					this._writer.WriteBitDouble(spline.ControlPointTolerance);

					//Numknots BL 72 This is stored as a LONG
					this._writer.WriteBitLong(spline.Knots.Count);
					//Numctrlpts BL 73 Number of 10's (and 41's, if weighted) that follow.
					this._writer.WriteBitLong(spline.ControlPoints.Count);

					//Weight B Seems to be an echo of the 4 bit on the flag for "weights present".
					this._writer.WriteBit(flag);

					foreach (double k in spline.Knots)
					{
						//Knot BD knot value
						this._writer.WriteBitDouble(k);
					}

					for (int i = 0; i < spline.ControlPoints.Count; i++)
					{
						//Control pt 3BD 10
						this._writer.Write3BitDouble(spline.ControlPoints[i]);
						if (flag)
						{
							//Weight D 41 if present as indicated by 4 bit on flag
							this._writer.WriteBitDouble(spline.Weights[i]);
						}
					}
					break;
				}
			case 2:
				{
					//Fit Tol BD 44
					this._writer.WriteBitDouble(spline.FitTolerance);
					//Beg tan vec 3BD 12 Beginning tangent direction vector (normalized).
					this._writer.Write3BitDouble(spline.StartTangent);
					//End tan vec 3BD 13 Ending tangent direction vector (normalized).
					this._writer.Write3BitDouble(spline.EndTangent);
					//num fit pts BL 74 Number of fit points.
					this._writer.WriteBitLong(spline.FitPoints.Count);

					foreach (XYZ fp in spline.FitPoints)
					{
						//Fit pt 3BD
						this._writer.Write3BitDouble(fp);
					}
					break;
				}
		}
	}

	private void writeSurface(Surface surface)
	{
		this.writeModelerGeometry(surface);

		this._writer.WriteBitShort(surface.UIsolines);
		this._writer.WriteBitShort(surface.VIsolines);
	}

	private void writeSurfaceEntityData(int classId, byte[] data)
	{
		this._writer.WriteBitLong(classId);

		//Data size is expressed in bits
		if (data != null && data.Length > 0)
		{
			this._writer.WriteBitLong(data.Length * 8);
			this._writer.WriteBytes(data);
		}
		else
		{
			this._writer.WriteBitLong(0);
		}
	}

	private void writeSweptSurface(SweptSurface sweptSurface)
	{
		this.writeSurface(sweptSurface);

		this._writer.WriteBitDouble(sweptSurface.DraftAngle);
		this._writer.WriteBitDouble(sweptSurface.DraftStartDistance);
		this._writer.WriteBitDouble(sweptSurface.DraftEndDistance);
		this._writer.WriteBitDouble(sweptSurface.TwistAngle);
		this._writer.WriteBitDouble(sweptSurface.ScaleFactor);
		this._writer.WriteBitDouble(sweptSurface.AlignAngle);
		this._writer.WriteBit(sweptSurface.IsSolid);
		this._writer.WriteBitShort((short)sweptSurface.SweepAlignment);
		this._writer.WriteBitShort(sweptSurface.Unknown71);
		this._writer.WriteBit(sweptSurface.AlignStart);
		this._writer.WriteBit(sweptSurface.Bank);
		this._writer.WriteBit(sweptSurface.BasePointSet);
		this._writer.Write3BitDouble(sweptSurface.ReferenceVector);
		this._writer.WriteBit(sweptSurface.SweepEntityTransformComputed);
		this._writer.WriteBit(sweptSurface.PathEntityTransformComputed);
		this.writeMatrix4(sweptSurface.SweepEntityTransform);
		this.writeMatrix4(sweptSurface.PathEntityTransform);

		this.writeMatrix4(sweptSurface.SweepTransform);
		this.writeMatrix4(sweptSurface.PathTransform);

		this.writeSurfaceEntityData(sweptSurface.ClassId ?? 0, sweptSurface.BinaryData);
		this.writeSurfaceEntityData(sweptSurface.PathClassId ?? 0, sweptSurface.PathBinaryData);
	}

	private void writeTableCell(TableEntity.Cell cell)
	{
		//BL 90 Cell state flags:
		this._writer.WriteBitLong((int)cell.StateFlags);
		//TV 300 Tooltip
		this._writer.WriteVariableText(cell.ToolTip);
		//BL 91 32 bit integer containing custom data
		this._writer.WriteBitLong(cell.CustomData);

		//... Custom data collection, see paragraph 20.4.100.
		this._writer.WriteBitLong(cell.CustomDataCollection.Count);
		foreach (TableEntity.CustomDataEntry entry in cell.CustomDataCollection)
		{
			this.writeCustomTableData(entry);
		}

		//BL 92 Has linked data flags, 0 = false, 1 = true If has linked data
		this._writer.WriteBitLong(cell.HasLinkedData ? 1 : 0);
		if (cell.HasLinkedData)
		{
			//H 340 Handle to data link object (hard pointer).
			this._writer.HandleReference(null);
			//BL 93 Row count.
			this._writer.WriteBitLong(0);
			//BL 94 Column count.
			this._writer.WriteBitLong(0);
			//BL 96 Unknown.
			this._writer.WriteBitLong(0);
			//End if has linked data
			throw new Exception();
		}

		//BL 95 Number of cell contents
		this._writer.WriteBitLong(cell.Contents.Count);
		foreach (TableEntity.CellContent cellContent in cell.Contents)
		{
			this.writeTableCellContent(cellContent);
		}

		this.writeCellStyle(cell.StyleOverride);

		//BL 90 Cell style ID, points to the cell style in the table’s table style that is used as the
		//base cell style for the cell. 0 if not present.
		this._writer.WriteBitLong(cell.Style != null ? cell.Style.Id : 0);

		//BL 91 Unknown flag
		this._writer.WriteBitLong(0);
		//if (unknownFlag != 0)
		//{
		//	//If unknown flag is non-zero
		//	//BL 91 Unknown
		//	this._writer.WriteBitLong();
		//	//BD 40 Unknown
		//	this._writer.WriteBitDouble();
		//	//BD 40 Unknown
		//	this._writer.WriteBitDouble();
		//	//BL Geometry data flags
		//	var geomFlags = this._writer.WriteBitLong();

		//	//H Unknown ()
		//	template.UnknownHandle = this.handleReference();
		//	if (geomFlags != 0)
		//	{
		//		cell.Geometry = new CellContentGeometry();
		//		this.readCellContentGeometry(cell.Geometry);
		//	}
		//}
	}

	private void writeTableCellContent(TableEntity.CellContent content)
	{
		//BL 90 Cell content type:
		this._writer.WriteBitLong((int)content.ContentType);

		switch (content.ContentType)
		{
			case TableEntity.TableCellContentType.Unknown:
				break;
			case TableEntity.TableCellContentType.Value:
				this.writeCadValue(content.CadValue);
				break;
			case TableEntity.TableCellContentType.Field:
				//H 340 Handle to AcDbField object (hard pointer).
				this._writer.HandleReference(DwgReferenceType.HardPointer, null);
				break;
			case TableEntity.TableCellContentType.Block:
				//H 340 Handle to block record (hard pointer).
				this._writer.HandleReference(DwgReferenceType.HardPointer, null);
				break;
		}

		//BL 91 Number of attributes
		this._writer.WriteBitLong(0);
		//for (int i = 0; i < natts; i++)
		//{
		//	TableAttribute tableAttribute = new TableAttribute();
		//	CadTableAttributeTemplate attTemplate = new CadTableAttributeTemplate(tableAttribute);

		//	//H 330 Handle to attribute definition (ATTDEF), soft pointer.
		//	attTemplate.AttDefHandle = this.handleReference();
		//	//TV 301 Attribute value.
		//	tableAttribute.Value = this._writer.WriteVariableText();
		//	//BL 92 Index (starts at 1).
		//	this._writer.WriteBitLong();
		//	//End repeat attributes
		//}

		//BS 170 Has content format overrides flag
		this._writer.WriteBitShort((short)(content.Format.HasData ? 1 : 0));
		if (content.Format.HasData)
		{
			this.writeCellContentFormat(content.Format);
		}
	}

	private void writeTableCellData(TableEntity.Cell cell)
	{
		//Cell type BS 171 1 = text, 2 = block.
		//In AutoCAD 2007 a cell can contain either 1 text
		//or 1 block.In AutoCAD 2008 this changed(TODO).
		this._writer.WriteBitShort((short)cell.Type);

		//Cell edge flags RC 172
		this._writer.WriteByte((byte)cell.EdgeFlags);

		//Cell merged value B 173 Determines whether this cell is merged with another cell.
		this._writer.WriteBit(cell.MergedValue);
		//Autofit flag B 174
		this._writer.WriteBit(cell.AutoFit);
		//Merged width flag BL 175 Represents the horizontal number of merged cells.
		this._writer.WriteBitLong(cell.BorderWidth);
		//Merged height flag BL 176 Represents the vertical number of merged cells.
		this._writer.WriteBitLong(cell.BorderHeight);
		//Rotation value BD 145
		this._writer.WriteBitDouble(cell.Rotation);

		//H 344 for text cell, 340 for block cell (hard pointer)
		BlockRecord blockRecord = cell.Contents
			.Select(c => c.CadValue.Value)
			.OfType<BlockRecord>()
			.FirstOrDefault();
		this._writer.HandleReference(DwgReferenceType.HardPointer, blockRecord);

		switch (cell.Type)
		{
			//In AutoCAD 2007 a cell can contain either 1 text block.
			case CellType.Text when blockRecord == null && !this.R2007Plus:
				//Text string TV 1 Present only if 344 value below is 0
				string text = cell.Contents
					.Select(c => c.CadValue)
					.FirstOrDefault(v => v.Value is string)?.Value as string;
				this._writer.WriteVariableText(text);
				break;
			case CellType.Block:
				//Block scale BD 144
				this._writer.WriteBitDouble(cell.BlockScale);
				//Has attributes flag B
				this._writer.WriteBit(false);
				break;
		}

		//Common to both text and block cells:
		//has override flag B
		CellStyle styleOverride = cell.StyleOverride;
		CellOverrideFlags flags = styleOverride.OverrideFlags;
		this._writer.WriteBit(flags != CellOverrideFlags.None);
		if (flags != CellOverrideFlags.None)
		{
			//Cell flag override BL 177 (deprecated)
			this._writer.WriteBitLong((int)flags);

			//Virtual edge flag RC 178 Determines which edges are virtual, see also the
			//explanation on the cell edge flags above.When an
			//edge is virtual, that edge has no border overrides.
			//1 = top, 2 = right, 4 = bottom, 8 = left.
			this._writer.WriteByte((byte)cell.VirtualEdgeFlag);

			if (flags.HasFlag(CellOverrideFlags.CellAlignment))
			{
				//Cell alignment RS 170 Present only if bit 0x01 is set in cell flag
				this._writer.WriteBitShort((short)styleOverride.CellAlignment);
			}
			if (flags.HasFlag(CellOverrideFlags.BackgroundFillNone))
			{
				//Background fill none B 283 Present only if bit 0x02 is set in cell flag
				this._writer.WriteBit(styleOverride.IsFillColorOn);
			}
			if (flags.HasFlag(CellOverrideFlags.BackgroundColor))
			{
				//Background color CMC 63 Present only if bit 0x04 is set in cell flag
				this._writer.WriteCmColor(styleOverride.BackgroundColor, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.ContentColor))
			{
				//Content color CMC 64 Present only if bit 0x08 is set in cell flag
				this._writer.WriteCmColor(styleOverride.ContentColor, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.TextStyle))
			{
				//Text style H 7 Present only if bit 0x10 is set in cell flag
				this._writer.HandleReference(DwgReferenceType.HardPointer, styleOverride.TextStyle);
			}
			if (flags.HasFlag(CellOverrideFlags.TextHeight))
			{
				//Text height BD 140 Present only if bit 0x20 is set in cell flag
				this._writer.WriteBitDouble(styleOverride.TextHeight);
			}

			if (flags.HasFlag(CellOverrideFlags.TopGridColor))
			{
				//Top grid color CMC 69 Present only if bit 0x00040 is set in cell flag
				this._writer.WriteCmColor(styleOverride.TopBorder.Color, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.TopGridLineWeight))
			{
				//Top grid lineweight BS 279 Present only if bit 0x00400 is set in cell flag
				this._writer.WriteBitShort((short)styleOverride.TopBorder.LineWeight);
			}
			if (flags.HasFlag(CellOverrideFlags.TopVisibility))
			{
				//Top visibility BS 289 Present only if bit 0x04000 is set in cell flag
				this._writer.WriteBitShort((short)(styleOverride.TopBorder.IsInvisible ? 0 : 1));
			}

			if (flags.HasFlag(CellOverrideFlags.RightGridColor))
			{
				//Right grid color CMC 65 Present only if bit 0x00080 is set in cell flag
				this._writer.WriteCmColor(styleOverride.RightBorder.Color, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.RightGridLineWeight))
			{
				//Right grid lineweight BS 275 Present only if bit 0x00800 is set in cell flag
				this._writer.WriteBitShort((short)styleOverride.RightBorder.LineWeight);
			}
			if (flags.HasFlag(CellOverrideFlags.RightVisibility))
			{
				//Right visibility BS 285 Present only if bit 0x08000 is set in cell flag
				this._writer.WriteBitShort((short)(styleOverride.RightBorder.IsInvisible ? 0 : 1));
			}

			if (flags.HasFlag(CellOverrideFlags.BottomGridColor))
			{
				//Bottom grid color CMC 66 Present only if bit 0x00100 is set in cell flag
				this._writer.WriteCmColor(styleOverride.BottomBorder.Color, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.BottomGridLineWeight))
			{
				//Bottom grid lineweight BS 276 Present only if bit 0x01000 is set in cell flag
				this._writer.WriteBitShort((short)styleOverride.BottomBorder.LineWeight);
			}
			if (flags.HasFlag(CellOverrideFlags.BottomVisibility))
			{
				//Bottom visibility BS 286 Present only if bit 0x10000 is set in cell flag
				this._writer.WriteBitShort((short)(styleOverride.BottomBorder.IsInvisible ? 0 : 1));
			}

			if (flags.HasFlag(CellOverrideFlags.LeftGridColor))
			{
				//Left grid color CMC 68 Present only if bit 0x00200 is set in cell flag
				this._writer.WriteCmColor(styleOverride.LeftBorder.Color, this.R2004Pre);
			}
			if (flags.HasFlag(CellOverrideFlags.LeftGridLineWeight))
			{
				//Left grid lineweight BS 278 Present only if bit 0x02000 is set in cell flag
				this._writer.WriteBitShort((short)styleOverride.LeftBorder.LineWeight);
			}
			if (flags.HasFlag(CellOverrideFlags.LeftVisibility))
			{
				//Left visibility BS 288 Present only if bit 0x20000 is set in cell flag
				this._writer.WriteBitShort((short)(styleOverride.LeftBorder.IsInvisible ? 0 : 1));
			}
		}

		//R2007+:
		if (this.R2007Plus)
		{
			//Unknown BL
			this._writer.WriteBitLong(0);
			//Value fields … See paragraph 20.4.98.
			CadValue value = cell.Contents
				.Select(c => c.CadValue)
				.FirstOrDefault(v => v.Value is not BlockRecord);
			if (value == null)
			{
				value = new CadValue();
				value.IsEmpty = true;
			}

			this.writeCadValue(value);
		}
	}

	private void writeTableContent(TableContent content)
	{
		//TV 1 Name
		this._writer.WriteVariableText(content.Name);
		//TV 300 Description AcDbLinkedTableData fields
		this._writer.WriteVariableText(content.Description);

		//BL 90 Number of columns
		this._writer.WriteBitLong(content.Columns.Count);
		//Begin repeat columns
		foreach (TableEntity.Column column in content.Columns)
		{
			//TV 300 Column name
			this._writer.WriteVariableText(column.Name);
			//BL 91 32 bit integer containing custom data
			this._writer.WriteBitLong(column.CustomData);

			//BL 90 Number of custom data items
			this._writer.WriteBitLong(column.CustomDataCollection.Count);
			//Begin repeat custom data items
			foreach (var entry in column.CustomDataCollection)
			{
				//Custom data collection, see paragraph 20.4.100
				this.writeCustomTableData(entry);
			}

			//Cell style data, see paragraph 20.4.101.4, this contains cell style overrides for the column.
			this.writeCellStyle(column.CellStyleOverride);

			//BL 90 Cell style ID, points to the cell style in the table’s table style that is used as the
			//base cell style for the column. 0 if not present.
			this._writer.WriteBitLong(column.CellStyle != null ? column.CellStyle.Id : 0);

			//BD 40 Column width.
			this._writer.WriteBitDouble(column.Width);
			//End repeat columns
		}

		//BL 91 Number of rows.
		this._writer.WriteBitLong(content.Rows.Count);
		foreach (var row in content.Rows)
		{
			//BL 90 Number of cells in row.
			this._writer.WriteBitLong(row.Cells.Count);
			//Begin repeat cells
			foreach (var cell in row.Cells)
			{
				this.writeTableCell(cell);
			}

			//BL 91 32 bit integer containing custom data
			this._writer.WriteBitLong(row.CustomData);

			//BL 90 Number of custom data items
			this._writer.WriteBitLong(row.CustomDataCollection.Count);
			foreach (var entry in row.CustomDataCollection)
			{
				//Custom data collection, see paragraph 20.4.100
				this.writeCustomTableData(entry);
			}

			//Cell style data, see paragraph 20.4.101.4, this contains cell style overrides for the row.
			this.writeCellStyle(row.CellStyleOverride);

			//BL 90 Cell style ID, points to the cell style in the table’s table style that is used as the
			//base cell style for the column. 0 if not present.
			this._writer.WriteBitLong(row.CellStyle != null ? row.CellStyle.Id : 0);

			//40 Row height
			this._writer.WriteBitDouble(row.Height);
		}

		//BL Number of cell contents that contain a field reference.
		this._writer.WriteBitLong(0);
		//Begin repeat field references
		//for (int n = 0; n < nfields; n++)
		//{
		//	//H Handle to field (AcDbField), hard owner.
		//	this._mergedReaders.HandleReference();
		//}

		//The table’s cell style override fields (see paragraph 20.4.101.4). The table’s
		//base cell style is the table style’s overall cell style (present from R2010 onwards).
		this.writeCellStyle(content.CellStyleOverride);

		//Bl 90 Number of merged cell ranges
		this._writer.WriteBitLong(content.MergedCellRanges.Count);
		foreach (var cellRange in content.MergedCellRanges)
		{
			//BL 91 Top row index
			this._writer.WriteBitLong(cellRange.TopRowIndex);
			//BL 92 Left column index
			this._writer.WriteBitLong(cellRange.LeftColumnIndex);
			//BL 93 Bottom row index
			this._writer.WriteBitLong(cellRange.BottomRowIndex);
			//BL 94 Right column index
			this._writer.WriteBitLong(cellRange.RightColumnIndex);
		}

		//H 340 Handle to table style(hard pointer).
		this._writer.HandleReference(DwgReferenceType.HardPointer, content.Style);
	}

	private void writeTableEntity(TableEntity table)
	{
		this.writeCommonInsertData(table);

		if (this.R2010Plus)
		{
			//RC Unknown (default 0)
			this._writer.WriteByte(0);
			//H Unknown (soft pointer, default NULL)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, null);
			//BL Unknown (default 0)
			this._writer.WriteBitLong(0);

			//R2013
			if (this.R2013Plus)
			{
				//Unknown (default 0)
				this._writer.WriteBitLong(0);
			}
			else
			{
				//R2010
				//B Unknown (default true)
				this._writer.WriteBit(true);
			}

			//Here the table content is present (see TABLECONTENT object),
			//without the common OBJECT data.
			//See paragraph 20.4.97.
			this.writeTableContent(table.Content);

			//BS Unknown (default 38)
			this._writer.WriteBitShort(38);
			//3BD 11 Horizontal direction
			this._writer.Write3BitDouble(table.HorizontalDirection);

			//BL Has break data flag (0 = no break data, 1 = has break data)
			//Begin break data(optional)
			this._writer.WriteBitLong(table.HasBreadData ? 1 : 0);
			if (table.HasBreadData)
			{
				//BL Option flags:
				this._writer.WriteBitLong((int)table.BreakData.Flags);
				//BL Flow direction:
				this._writer.WriteBitLong((int)table.BreakData.FlowDirection);
				//BD Break spacing
				this._writer.WriteBitDouble(table.BreakData.BreakSpacing);
				//BL Unknown flags
				this._writer.WriteBitLong(0);
				//BL Unknown flags
				this._writer.WriteBitLong(0);
				//BL Number of manual positions (break heights)
				this._writer.WriteBitLong(table.BreakData.Heights.Count);
				foreach (var breakHeight in table.BreakData.Heights)
				{
					//3BD Position
					this._writer.Write3BitDouble(breakHeight.Position);
					//BD Height
					this._writer.WriteBitDouble(breakHeight.Height);
					//BL Flags(meaning unknown)
					this._writer.WriteBitLong(0);
				}
			}

			//BL Number of break row ranges (there is always at least 1)
			this._writer.WriteBitLong(table.BreakRowRanges.Count);
			foreach (var breakRowRange in table.BreakRowRanges)
			{
				//3BD Position
				this._writer.Write3BitDouble(breakRowRange.Position);
				//BL Start row index
				this._writer.WriteBitLong(breakRowRange.StartRowIndex);
				//BL End row index
				this._writer.WriteBitLong(breakRowRange.EndRowIndex);
			}

			return;
		}

		//Until R2007

		//Common:
		//Flag for table value BS 90
		//	Bit flags, 0x06(0x02 + 0x04): has block,
		//	0x10: table direction, 0 = up, 1 = down,
		//	0x20: title suppressed.
		//	Normally 0x06 is always set.
		this._writer.WriteBitShort((short)table.ValueFlag);

		//Hor.Dir.Vector 3BD 11
		this._writer.Write3BitDouble(table.HorizontalDirection);

		//Number of columns BL 92
		this._writer.WriteBitLong(table.Columns.Count);
		//Number of rows BL 91
		this._writer.WriteBitLong(table.Rows.Count);

		//Column widths BD 142 Repeats “# of columns” times
		foreach (var c in table.Columns)
		{
			//Column widths BD 142 Repeats “# of columns” times
			this._writer.WriteBitDouble(c.Width);
		}

		//Row heights BD 141 Repeats “# of rows” times
		foreach (var r in table.Rows)
		{
			//Row heights BD 141 Repeats “# of rows” times
			this._writer.WriteBitDouble(r.Height);
		}

		//Cells have more handles
		//H 342 Table Style ID (hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, table.Style);

		for (int n = 0; n < table.Rows.Count; n++)
		{
			for (int m = 0; m < table.Columns.Count; m++)
			{
				//Cell data, repeats for all cells in n x m table:
				//Rows without all the cells are completed with default ones
				var cells = table.Rows[n].Cells;
				TableEntity.Cell cell = m < cells.Count ? cells[m] : new TableEntity.Cell();
				this.writeTableCellData(cell);
			}
		}

		//Common:
		//End Cell Data(remaining data applies to entire table)
		//Has table overrides B
		TableStyle tableOverride = table.Content.StyleOverride;
		this._writer.WriteBit(tableOverride != null);
		if (tableOverride != null)
		{
			//Cell flag override BL 177 (deprecated)
			//Only the title suppressed override is kept by the table model.
			this._writer.WriteBitLong((int)TableEntity.TableOverrideFlags.TitleSuppressed);
			//Title suppressed B 280 Present only if bit 0x0001 is set in table overrides
			this._writer.WriteBit(tableOverride.SuppressTitle);
		}

		//End If has table overrides == 1
		//Has border color overrides B
		this._writer.WriteBit(false);
		//Has border lineweight overrides B
		this._writer.WriteBit(false);
		//Has border visibility overrides B
		this._writer.WriteBit(false);
	}

	private void writeTextEntity(TextEntity text)
	{
		//R13-14 Only:
		if (this.R13_14Only)
		{
			//Elevation BD ---
			this._writer.WriteBitDouble(text.InsertPoint.Z);
			//Insertion pt 2RD 10
			this._writer.WriteRawDouble(text.InsertPoint.X);
			this._writer.WriteRawDouble(text.InsertPoint.Y);

			//Alignment pt 2RD 11
			this._writer.WriteRawDouble(text.AlignmentPoint.X);
			this._writer.WriteRawDouble(text.AlignmentPoint.Y);

			//Extrusion 3BD 210
			this._writer.Write3BitDouble(text.Normal);
			//Thickness BD 39
			this._writer.WriteBitDouble(text.Thickness);
			//Oblique ang BD 51
			this._writer.WriteBitDouble(text.ObliqueAngle);
			//Rotation ang BD 50
			this._writer.WriteBitDouble(text.Rotation);
			//Height BD 40
			this._writer.WriteBitDouble(text.Height);
			//Width factor BD 41
			this._writer.WriteBitDouble(text.WidthFactor);
			//Text value TV 1
			this._writer.WriteVariableText(text.Value);
			//Generation BS 71
			this._writer.WriteBitShort((short)text.Mirror);
			//Horiz align. BS 72
			this._writer.WriteBitShort((short)text.HorizontalAlignment);
			//Vert align. BS 73
			this._writer.WriteBitShort((short)text.VerticalAlignment);
		}
		else
		{
			//DataFlags RC Used to determine presence of subsquent data
			byte dataFlags = 0;
			if (text.InsertPoint.Z == 0.0)
			{
				dataFlags = (byte)(dataFlags | 0b1);
			}
			if (text.AlignmentPoint == XYZ.Zero)
			{
				dataFlags = (byte)(dataFlags | 0b10);
			}
			if (text.ObliqueAngle == 0.0)
			{
				dataFlags = (byte)(dataFlags | 0b100);
			}
			if (text.Rotation == 0.0)
			{
				dataFlags = (byte)(dataFlags | 0b1000);
			}
			if (text.WidthFactor == 1.0)
			{
				dataFlags = (byte)(dataFlags | 0b10000);
			}
			if (text.Mirror == TextMirrorFlag.None)
			{
				dataFlags = (byte)(dataFlags | 0b100000);
			}
			if (text.HorizontalAlignment == TextHorizontalAlignment.Left)
			{
				dataFlags = (byte)(dataFlags | 0b1000000);
			}
			if (text.VerticalAlignment == TextVerticalAlignmentType.Baseline)
			{
				dataFlags = (byte)(dataFlags | 0b10000000);
			}

			this._writer.WriteByte(dataFlags);

			//Elevation RD --- present if !(DataFlags & 0x01)
			if ((dataFlags & 0b1) == 0)
			{
				this._writer.WriteRawDouble(text.InsertPoint.Z);
			}

			//Insertion pt 2RD 10
			this._writer.WriteRawDouble(text.InsertPoint.X);
			this._writer.WriteRawDouble(text.InsertPoint.Y);

			//Alignment pt 2DD 11 present if !(DataFlags & 0x02), use 10 & 20 values for 2 default values.
			if ((dataFlags & 0x2) == 0)
			{
				this._writer.WriteBitDoubleWithDefault(text.AlignmentPoint.X, text.InsertPoint.X);
				this._writer.WriteBitDoubleWithDefault(text.AlignmentPoint.Y, text.InsertPoint.Y);
			}

			//Extrusion BE 210
			this._writer.WriteBitExtrusion(text.Normal);
			//Thickness BT 39
			this._writer.WriteBitThickness(text.Thickness);

			//Oblique ang RD 51 present if !(DataFlags & 0x04)
			if ((dataFlags & 0x4) == 0)
				this._writer.WriteRawDouble(text.ObliqueAngle);
			//Rotation ang RD 50 present if !(DataFlags & 0x08)
			if ((dataFlags & 0x8) == 0)
				this._writer.WriteRawDouble(text.Rotation);

			//Height RD 40
			this._writer.WriteRawDouble(text.Height);

			//Width factor RD 41 present if !(DataFlags & 0x10)
			if ((dataFlags & 0x10) == 0)
				this._writer.WriteRawDouble(text.WidthFactor);

			//Text value TV 1
			this._writer.WriteVariableText(text.Value);

			//Generation BS 71 present if !(DataFlags & 0x20)
			if ((dataFlags & 0x20) == 0)
				this._writer.WriteBitShort((short)text.Mirror);
			//Horiz align. BS 72 present if !(DataFlags & 0x40)
			if ((dataFlags & 0x40) == 0)
				this._writer.WriteBitShort((short)text.HorizontalAlignment);
			//Vert align. BS 73 present if !(DataFlags & 0x80)
			if ((dataFlags & 0x80) == 0)
				this._writer.WriteBitShort((short)text.VerticalAlignment);
		}

		//Common:
		//Common Entity Handle Data H 7 STYLE(hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, text.Style);
	}

	private void writeTolerance(Tolerance tolerance)
	{
		//R13 - R14 Only:
		if (this.R13_14Only)
		{
			//Unknown short S
			this._writer.WriteBitShort(0);
			//Height BD --
			this._writer.WriteBitDouble(0.0);
			//Dimgap(?) BD dimgap at time of creation, *dimscale
			this._writer.WriteBitDouble(0.0);
		}

		//Common:
		//Ins pt 3BD 10
		this._writer.Write3BitDouble(tolerance.InsertionPoint);
		//X direction 3BD 11
		this._writer.Write3BitDouble(tolerance.Direction);
		//Extrusion 3BD 210 etc.
		this._writer.Write3BitDouble(tolerance.Normal);
		//Text string BS 1
		this._writer.WriteVariableText(tolerance.Text);

		//Common Entity Handle Data
		//H DIMSTYLE(hard pointer)
		this._writer.HandleReference(DwgReferenceType.HardPointer, tolerance.Style);
	}

	private void writeVertex(Vertex vertex)
	{
		//Flags EC 70 NOT bit-pair-coded.
		this._writer.WriteByte((byte)vertex.Flags);
		//Point 3BD 10
		this._writer.Write3BitDouble(vertex.Location);
	}

	private void writeVertex2D(Vertex2D vertex)
	{
		//Flags EC 70 NOT bit-pair-coded.
		this._writer.WriteByte((byte)(vertex.Flags));

		//Point 3BD 10 NOTE THAT THE Z SEEMS TO ALWAYS BE 0.0! The Z must be taken from the 2D POLYLINE elevation.
		this._writer.WriteBitDouble(vertex.Location.X);
		this._writer.WriteBitDouble(vertex.Location.Y);
		this._writer.WriteBitDouble(0.0);

		//Start width BD 40 If it's negative, use the abs val for start AND end widths (and note that no end width will be present).
		//This is a compression trick for cases where the start and end widths are identical and non-0.
		if (vertex.StartWidth != 0.0 && vertex.EndWidth == vertex.StartWidth)
		{
			this._writer.WriteBitDouble(0.0 - (double)vertex.StartWidth);
		}
		else
		{
			this._writer.WriteBitDouble(vertex.StartWidth);
			//End width BD 41 Not present if the start width is < 0.0; see above.
			this._writer.WriteBitDouble(vertex.EndWidth);
		}

		//Bulge BD 42
		this._writer.WriteBitDouble(vertex.Bulge);

		//R2010+:
		if (this.R2010Plus)
		{
			//Vertex ID BL 91
			this._writer.WriteBitLong(vertex.Id);
		}

		//Common:
		//Tangent dir BD 50
		this._writer.WriteBitDouble(vertex.CurveTangent);
	}

	private void writeViewport(Viewport viewport)
	{
		//Center 3BD 10
		this._writer.Write3BitDouble(viewport.Center);
		//Width BD 40
		this._writer.WriteBitDouble(viewport.Width);
		//Height BD 41
		this._writer.WriteBitDouble(viewport.Height);

		//R2000 +:
		if (this.R2000Plus)
		{
			//View Target 3BD 17
			this._writer.Write3BitDouble(viewport.ViewTarget);
			//View Direction 3BD 16
			this._writer.Write3BitDouble(viewport.ViewDirection);
			//View Twist Angle BD 51
			this._writer.WriteBitDouble(viewport.TwistAngle);
			//View Height BD 45
			this._writer.WriteBitDouble(viewport.ViewHeight);
			//Lens Length BD 42
			this._writer.WriteBitDouble(viewport.LensLength);
			//Front Clip Z BD 43
			this._writer.WriteBitDouble(viewport.FrontClipPlane);
			//Back Clip Z BD 44
			this._writer.WriteBitDouble(viewport.BackClipPlane);
			//Snap Angle BD 50
			this._writer.WriteBitDouble(viewport.SnapAngle);
			//View Center 2RD 12
			this._writer.Write2RawDouble(viewport.ViewCenter);
			//Snap Base 2RD 13
			this._writer.Write2RawDouble(viewport.SnapBase);
			//Snap Spacing 2RD 14
			this._writer.Write2RawDouble(viewport.SnapSpacing);
			//Grid Spacing 2RD 15
			this._writer.Write2RawDouble(viewport.GridSpacing);
			//Circle Zoom BS 72
			this._writer.WriteBitShort(viewport.CircleZoomPercent);
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//Grid Major BS 61
			this._writer.WriteBitShort(viewport.MajorGridLineFrequency);
		}

		//R2000 +:
		if (this.R2000Plus)
		{
			//Frozen Layer Count BL
			this._writer.WriteBitLong(viewport.FrozenLayers.Count);
			//Status Flags BL 90
			this._writer.WriteBitLong((int)viewport.Status);
			//Style Sheet TV 1
			this._writer.WriteVariableText(string.Empty);   //This is never used
															//Render Mode RC 281
			this._writer.WriteByte((byte)viewport.RenderMode);
			//UCS at origin B 74
			this._writer.WriteBit(viewport.DisplayUcsIcon);
			//UCS per Viewport B 71
			this._writer.WriteBit(viewport.UcsPerViewport);
			//UCS Origin 3BD 110
			this._writer.Write3BitDouble(viewport.UcsOrigin);
			//UCS X Axis 3BD 111
			this._writer.Write3BitDouble(viewport.UcsXAxis);
			//UCS Y Axis 3BD 112
			this._writer.Write3BitDouble(viewport.UcsYAxis);
			//UCS Elevation BD 146
			this._writer.WriteBitDouble(viewport.Elevation);
			//UCS Ortho View Type BS 79
			this._writer.WriteBitShort((short)viewport.UcsOrthographicType);
		}

		//R2004 +:
		if (this.R2004Plus)
		{
			//ShadePlot Mode BS 170
			this._writer.WriteBitShort((short)viewport.ShadePlotMode);
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//Use def. lights B 292
			this._writer.WriteBit(viewport.UseDefaultLighting);
			//Def.lighting type RC 282
			this._writer.WriteByte((byte)viewport.DefaultLightingType);
			//Brightness BD 141
			this._writer.WriteBitDouble(viewport.Brightness);
			//Contrast BD 142
			this._writer.WriteBitDouble(viewport.Contrast);
			//Ambient light color CMC 63
			this._writer.WriteCmColor(viewport.AmbientLightColor);
		}

		//R13 - R14 Only:
		if (this.R13_14Only)
		{
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		}

		//R2000 +:
		if (this.R2000Plus)
		{
			foreach (var layer in viewport.FrozenLayers)
			{
				if (this.R2004Plus)
				{
					//H 341 Frozen Layer Handles(use count from above)
					//(hard pointer until R2000, soft pointer from R2004 onwards)
					this._writer.HandleReference(DwgReferenceType.SoftPointer, layer);
				}
				else
				{
					this._writer.HandleReference(DwgReferenceType.HardPointer, layer);
				}
			}

			//H 340 Clip boundary handle(soft pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, viewport.Boundary);
		}

		//R2000:
		if (this._version == ACadVersion.AC1015)
		{
			//H VIEWPORT ENT HEADER((hard pointer))
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		}

		//R2000 +:
		if (this.R2000Plus)
		{
			//TODO: Implement viewport UCS
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
		}

		//R2007 +:
		if (this.R2007Plus)
		{
			//H 332 Background(soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, null);
			//H 348 Visual Style(hard pointer)
			this._writer.HandleReference(DwgReferenceType.HardPointer, null);
			//H 333 Shadeplot ID(soft pointer)
			this._writer.HandleReference(DwgReferenceType.SoftPointer, null);
			//H 361 Sun(hard owner)
			this._writer.HandleReference(DwgReferenceType.HardOwnership, null);
		}
	}

	private void writeWire(ModelerGeometry.Wire wire)
	{
		//Wire type RC X
		this._writer.WriteByte(wire.Type);
		//Wire selection marker BL X
		this._writer.WriteBitLong(wire.SelectionMarker);
		//Wire color BS X
		this._writer.WriteBitShort((short)wire.Color.Index);
		//Wire Acis Index BL X
		this._writer.WriteBitLong(wire.AcisIndex);

		//Wire # of points BL X
		this._writer.WriteBitLong(wire.Points.Count);
		foreach (XYZ point in wire.Points)
		{
			//Point 3BD X Repeats “Wire # of points” times.
			this._writer.Write3BitDouble(point);
		}

		//Transform present B X
		this._writer.WriteBit(wire.ApplyTransformPresent);
		if (wire.ApplyTransformPresent)
		{
			//X Axis 3BD X
			this._writer.Write3BitDouble(wire.XAxis);
			//Y Axis 3BD X
			this._writer.Write3BitDouble(wire.YAxis);
			//Z Axis 3BD X
			this._writer.Write3BitDouble(wire.ZAxis);
			//Translation 3BD X
			this._writer.Write3BitDouble(wire.Translation);
			//Scale BD X
			this._writer.WriteBitDouble(wire.Scale);
			//Has rotation B X
			this._writer.WriteBit(wire.HasRotation);
			//Has reflection B X
			this._writer.WriteBit(wire.HasReflection);
			//Has shear B X
			this._writer.WriteBit(wire.HasShear);
		}
	}

	private void writeXLine(XLine xline)
	{
		//3 RD: a point on the construction line
		this._writer.Write3BitDouble(xline.FirstPoint);
		//3 RD : another point
		this._writer.Write3BitDouble(xline.Direction);
	}
}