using ACadSharp.Entities;
using ACadSharp.Extensions;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using CSMath;
using CSMath.Extensions;
using CSUtilities.Extensions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace ACadSharp.IO.SVG
{
	internal class SvgXmlWriter : XmlTextWriter
	{
		public event NotificationEventHandler OnNotification;

		public SvgConfiguration Configuration { get; } = new();

		public Layout Layout { get; set; }
		private Color _insertColor = Color.Default;
		private string _insertPath = string.Empty;
		private int _patternId;
		private readonly HashSet<BlockRecord> _activeBlocks = new();
		private readonly Dictionary<BlockRecord, string> _blockSymbols = new();
		private readonly Dictionary<BlockRecord, BoundingBox> _blockBounds = new();

		public UnitsType Units { get; protected set; }

		public SvgXmlWriter(Stream stream, SvgConfiguration configuration) : this(stream, null, configuration)
		{
		}

		public SvgXmlWriter(Stream stream, Encoding? encoding, SvgConfiguration configuration) : base(stream, encoding)
		{
			this.Configuration = configuration;
		}

		public void WriteAttributeString(string localName, double value)
		{
			this.WriteAttributeString(localName, value, this.Units);
		}

		public void WriteAttributeString(string localName, double value, UnitsType units)
		{
			this.WriteAttributeString(localName, value.ToSvg(units));
		}

		public void WriteBlock(BlockRecord record)
		{
			this.Units = record.Units;
			this._blockBounds.Clear();

			BoundingBox box = this.visibleBounds(record, new HashSet<BlockRecord>());
			if (double.IsNaN(box.Min.X)) box = new BoundingBox(XYZ.Zero, new XYZ(1, 1, 0));

			this.startDocument(box, box, this.Units);

			foreach (var e in record.Entities)
			{
				this.writeEntity(e);
			}

			this.endDocument();
		}

		public void WriteLayout(Layout layout)
		{
			this.Layout = layout;
			this.Units = layout.PaperUnits.ToUnits();

			double paperWidth = layout.PaperWidth;
			double paperHeight = layout.PaperHeight;

			switch (layout.PaperRotation)
			{
				case PlotRotation.Degrees90:
				case PlotRotation.Degrees270:
					paperWidth = layout.PaperHeight;
					paperHeight = layout.PaperWidth;
					break;
			}

			XYZ lowerCorner = XYZ.Zero;
			XYZ upperCorner = new XYZ(paperWidth, paperHeight, 0.0);
			BoundingBox paper = new BoundingBox(lowerCorner, upperCorner);

			XYZ lowerMargin = layout.UnprintableMargin.BottomLeftCorner.Convert<XYZ>();
			XYZ upperMargin = upperCorner - layout.UnprintableMargin.TopCorner.Convert<XYZ>();
			BoundingBox margins = new BoundingBox(
				lowerMargin,
				upperMargin);

			this.startDocument(paper, null, UnitsType.Millimeters);

			Transform transform = new Transform(
				lowerMargin.ToPixelSize(UnitsType.Millimeters),
				new XYZ(layout.PrintScale),
				XYZ.Zero);

			foreach (var e in layout.AssociatedBlock.Entities)
			{
				this.writeEntity(e, transform);
			}

			this.endDocument();
		}

		protected void notify(string message, NotificationType type, Exception ex = null)
		{
			this.OnNotification?.Invoke(this, new NotificationEventArgs(message, type, ex));
		}

		protected void triggerNotification(object sender, NotificationEventArgs e)
		{
			this.OnNotification?.Invoke(sender, e);
		}

		protected void writeEntity(Entity entity, Transform transform)
		{
			if (!this.isVisible(entity)) return;
			if (this.Configuration.WriteObjectIds)
			{
				this.WriteStartElement("g");
				this.WriteAttributeString("data-handle", entity.Handle.ToString("X"));
				if (this._insertPath.Length > 0) this.WriteAttributeString("data-block-path", this._insertPath);
			}
			bool ocs = entity is Circle circleEntity && circleEntity.Normal != XYZ.AxisZ;
			if (ocs)
			{
				var circle = (Circle)entity;
				var frame = Matrix4.GetArbitraryAxis(circle.Normal);
				frame.M30 = frame.M20 * circle.Center.Z;
				frame.M31 = frame.M21 * circle.Center.Z;
				this.WriteStartElement("g"); this.writeTransform(transform);
				this.WriteStartElement("g"); this.writeTransform(new Transform(frame));
				transform = new Transform();
			}
			this.WriteComment($"{entity.ObjectName} | {entity.Handle}");

			switch (entity)
			{
				case Arc arc:
					this.writeArc(arc, transform);
					break;
				case Dimension dimension:
					this.writeDimension(dimension, transform);
					break;
				case Leader leader:
					this.writeLeader(leader, transform);
					break;
				case Line line:
					this.writeLine(line, transform);
					break;
				case Point point:
					this.writePoint(point, transform);
					break;
				case Circle circle:
					this.writeCircle(circle, transform);
					break;
				case Ellipse ellipse:
					this.writeEllipse(ellipse, transform);
					break;
				case Hatch hatch:
					this.writeHatch(hatch, transform);
					break;
				case Insert insert:
					this.writeInsert(insert, transform);
					break;
				case IPolyline polyline:
					this.writePolyline(polyline, transform);
					break;
				case IText text:
					this.writeText(text, transform);
					break;
				//case Spline spline:
				//	this.writeSpline(spline, transform);
				//	break;
				case Solid solid:
					this.writeSolid(solid, transform);
					break;
				default:
					this.notify($"[{entity.ObjectName}] Entity not implemented.", NotificationType.NotImplemented);
					break;
			}
			if (ocs) { this.WriteEndElement(); this.WriteEndElement(); }
			if (this.Configuration.WriteObjectIds) this.WriteEndElement();
		}

		private bool isVisible(Entity entity) => !entity.IsInvisible && entity.Layer.IsOn
			&& !entity.Layer.Flags.HasFlag(LayerFlags.Frozen)
			&& (entity is not IText text || !string.IsNullOrWhiteSpace(text.Value));

		private BoundingBox visibleBounds(BlockRecord record, HashSet<BlockRecord> visiting)
		{
			if (record == null || !visiting.Add(record)) return BoundingBox.Null;
			if (this._blockBounds.TryGetValue(record, out var cached)) { visiting.Remove(record); return cached; }
			var box = BoundingBox.Null;
			foreach (var entity in record.Entities.Where(this.isVisible))
			{
				BoundingBox bounds;
				if (entity is Insert insert)
				{
					var block = this.visibleBounds(insert.Block, visiting);
					var points = new List<XYZ>();
					foreach (double x in new[] { block.Min.X, block.Max.X })
					foreach (double y in new[] { block.Min.Y, block.Max.Y })
					foreach (double z in new[] { block.Min.Z, block.Max.Z }) points.Add(insert.GetTransform().ApplyTransform(new XYZ(x, y, z)));
					bounds = BoundingBox.FromPoints(points);
				}
				else if (entity is Circle circle) bounds = BoundingBox.FromPoints(circle.PolygonalVertexes(this.Configuration.ArcPoints));
				else bounds = entity.GetBoundingBox();
				if (!double.IsNaN(bounds.Min.X) && !double.IsInfinity(bounds.Min.X)) box = box.Merge(bounds);
			}
			visiting.Remove(record);
			this._blockBounds[record] = box;
			return box;
		}

		private Color resolveColor(IEntity entity)
		{
			if (entity.Color.IsByBlock) return this._insertColor;
			var color = entity.GetActiveColor();
			return color.IsByBlock || color.IsByLayer ? Color.Default : color;
		}

		private string colorSvg(IEntity entity) => this.colorSvg(this.resolveColor(entity));

		private string colorSvg(Color color)
		{
			if (color.Index == 7 && this.Configuration.BackgroundColor.HasValue)
			{
				var background = this.Configuration.BackgroundColor.Value;
				color = 0.2126 * background.R + 0.7152 * background.G + 0.0722 * background.B > 127 ? Color.Black : Color.Default;
			}
			else if (this.Layout != null && color.Equals(Color.Default))
			{
				color = Color.Black;
			}

			return $"rgb({color.R},{color.G},{color.B})";
		}

		private string createPath(params IEnumerable<IPolyline> polylines)
		{
			StringBuilder sb = new StringBuilder();

			foreach (var item in polylines)
			{
				var pts = item.GetPoints<XY>().ToArray();
				if (!pts.Any())
				{
					continue;
				}

				var pt = pts[0];
				sb.Append($"M {pt.ToPixelSize(this.Units).ToSvg()} ");
				for (int i = 1; i < pts.Length; i++)
				{
					pt = pts[i];
					sb.Append($"L {pt.ToPixelSize(this.Units).ToSvg()} ");
				}

				if (item.IsClosed)
				{
					sb.Append("Z");
				}
			}

			return sb.ToString();
		}

		private bool drawableLineType(LineType lineType)
		{
			return lineType.IsComplex && !lineType.HasShapes;
		}

		private void endDocument()
		{
			this.WriteEndElement();
			this.WriteEndDocument();
			this.Close();
		}

		private double getPointSize(IEntity entity)
		{
			return entity.GetActiveLineWeightType().GetLineWeightValue().ToPixelSize(this.Units);
		}

		private void startDocument(BoundingBox box, BoundingBox? viewBox, UnitsType units)
		{
			this.WriteStartDocument();

			this.WriteStartElement("svg");
			this.WriteAttributeString("xmlns", "http://www.w3.org/2000/svg");

			this.WriteAttributeString("width", box.Max.X - box.Min.X, units);
			this.WriteAttributeString("height", box.Max.Y - box.Min.Y, units);

			if (viewBox.HasValue)
			{
				var vb = viewBox.Value;
				this.WriteStartAttribute("viewBox");
				this.WriteValue(vb.Min.X.ToPixelSize(units));
				this.WriteValue(" ");
				this.WriteValue(vb.Min.Y.ToPixelSize(units));
				this.WriteValue(" ");
				this.WriteValue(vb.LengthX.ToPixelSize(units));
				this.WriteValue(" ");
				this.WriteValue(vb.LengthY.ToPixelSize(units));
				this.WriteEndAttribute();
			}

			this.WriteAttributeString("transform", $"scale(1,-1)");

			if (this.Layout != null)
			{
				this.WriteAttributeString("style", "background-color:white");
			}
		}

		private string svgPoints<T>(IEnumerable<T> points, Transform transform)
			where T : IVector, new()
		{
			if (!points.Any())
			{
				return string.Empty;
			}

			StringBuilder sb = new StringBuilder();
			sb.Append(points.First().ToPixelSize(this.Units).ToSvg());
			foreach (T point in points.Skip(1))
			{
				sb.Append(' ');
				sb.Append(point.ToPixelSize(this.Units).ToSvg());
			}

			return sb.ToString();
		}

		private void writeArc(Arc arc, Transform transform)
		{
			this.WriteStartElement("path");

			this.writeEntityHeader(arc, transform);

			//A rx ry rotation large-arc-flag sweep-flag x y

			XYZ start = arc.Center + arc.Radius * new XYZ(Math.Cos(arc.StartAngle), Math.Sin(arc.StartAngle), 0);
			XYZ end = arc.Center + arc.Radius * new XYZ(Math.Cos(arc.EndAngle), Math.Sin(arc.EndAngle), 0);
			double sweep = (arc.EndAngle - arc.StartAngle) % (2 * Math.PI);
			if (sweep < 0) sweep += 2 * Math.PI;
			var largeArc = sweep > Math.PI ? 1 : 0;

			StringBuilder sb = new StringBuilder();

			sb.Append($"M {start.ToPixelSize(this.Units).ToSvg()}");
			sb.Append($" ");
			sb.Append($"A {arc.Radius.ToPixelSize(this.Units)} {arc.Radius.ToPixelSize(this.Units)}");
			sb.Append($" ");
			sb.Append($"{0} {largeArc} {1} {end.ToPixelSize(this.Units).ToSvg()}");

			this.WriteAttributeString("d", sb.ToString());

			this.WriteAttributeString("fill", "none");

			this.WriteEndElement();
		}

		private void writeDimension(Dimension dimension, Transform transform)
		{
			this.WriteStartElement("g");

			foreach (Entity e in dimension.Block.Entities)
			{
				this.writeEntity(e, transform);
			}

			this.WriteEndElement();
		}

		private void writeCircle(Circle circle, Transform transform)
		{
			var loc = circle.Center;

			this.WriteStartElement("circle");

			this.writeEntityHeader(circle, transform);

			this.WriteAttributeString("r", circle.Radius);
			this.WriteAttributeString("cx", loc.X);
			this.WriteAttributeString("cy", loc.Y);

			this.WriteAttributeString("fill", "none");

			this.WriteEndElement();
		}

		private void writeDashes(IEnumerable<double> dashes)
		{
			StringBuilder sb = new StringBuilder();

			foreach (var d in dashes)
			{
				sb.Append(Math.Abs(d.ToPixelSize(this.Units)));
				sb.Append(' ');
			}

			this.WriteAttributeString("stroke-dasharray", sb.ToString().Trim());
		}

		private void writeDashes(LineType lineType, double pointSize)
		{
			StringBuilder sb = new StringBuilder();
			foreach (LineType.Segment segment in lineType.Segments)
			{
				if (segment.IsPoint)
				{
					sb.Append(pointSize.ToPixelSize(this.Units));
				}
				else
				{
					sb.Append(Math.Abs(segment.Length.ToPixelSize(this.Units)));
				}

				sb.Append(' ');
			}

			this.WriteAttributeString("stroke-dasharray", sb.ToString().Trim());
		}

		private void writeEllipse(Ellipse ellipse, Transform transform)
		{
			if (ellipse.IsFullEllipse)
			{
				this.WriteStartElement("path");

				this.writeEntityHeader(ellipse, transform);

				StringBuilder sb = new StringBuilder();

				XYZ start = ellipse.PolarCoordinateRelativeToCenter(0);
				XYZ end = ellipse.PolarCoordinateRelativeToCenter(Math.PI);

				sb.Append($"M {start.ToPixelSize(this.Units).ToSvg()} ");
				sb.Append($"A {ellipse.MajorAxis / 2} {ellipse.MinorAxis / 2} {MathHelper.RadToDeg(ellipse.Rotation)} {0} {1} {end.ToPixelSize(this.Units).ToSvg()} ");

				start = ellipse.PolarCoordinateRelativeToCenter(Math.PI);
				end = ellipse.PolarCoordinateRelativeToCenter(MathHelper.TwoPI);
				sb.Append($"A {ellipse.MajorAxis / 2} {ellipse.MinorAxis / 2} {MathHelper.RadToDeg(ellipse.Rotation)} {0} {1} {end.ToPixelSize(this.Units).ToSvg()}");

				//A rx ry rotation large-arc-flag sweep-flag x y
				this.WriteAttributeString("d", sb.ToString());

				this.WriteAttributeString("fill", "none");
				this.WriteEndElement();
			}
			else
			{
				this.WriteStartElement("polyline");

				this.writeEntityHeader(ellipse, transform);

				var vertices = ellipse.PolygonalVertexes(256);
				string pts = this.svgPoints(vertices, transform);
				this.WriteAttributeString("points", pts);
				this.WriteAttributeString("fill", "none");

				this.WriteEndElement();

				return;

				//TODO: Fix the ellipse generation
				this.WriteStartElement("path");

				this.writeEntityHeader(ellipse, transform);

				ellipse.GetEndVertices(out XYZ start, out XYZ end);

				//A rx ry rotation large-arc-flag sweep-flag x y
				this.WriteAttributeString("d", $"M {start.ToPixelSize(this.Units).ToSvg()} A {ellipse.MajorAxis} {ellipse.MinorAxis} {MathHelper.RadToDeg(ellipse.Rotation)} {0} {1} {end.ToPixelSize(this.Units).ToSvg()}");

				this.WriteAttributeString("fill", "none");
				this.WriteEndElement();
			}
		}

		private void writeEntity(Entity entity)
		{
			this.writeEntity(entity, new Transform());
		}

		private void writeEntityAsPath<T>(Entity entity, Transform transform, params IEnumerable<T> points)
			where T : IVector
		{
			//Will be needed to write the linetypes that use shapes
			double pointSize = this.getPointSize(entity);
			var lines = entity.GetActiveLineType().CreateLineTypeShape(pointSize, points);

			this.WriteStartElement("path");

			this.writeEntityHeader(entity, transform);

			this.WriteAttributeString("d", this.createPath(lines));

			this.WriteEndElement();
		}

		private void writeEntityHeader(IEntity entity, Transform transform, bool drawStroke = true)
		{
			Color color = this.resolveColor(entity);

			this.WriteAttributeString("vector-effect", "non-scaling-stroke");

			if (drawStroke)
			{
				this.WriteAttributeString("stroke", this.colorSvg(color));
			}
			else
			{
				this.WriteAttributeString("stroke", "none");
			}

			var lineWeight = entity.GetActiveLineWeightType();
			this.WriteAttributeString("stroke-width", $"{this.Configuration.GetLineWeightValue(lineWeight, this.Units).ToSvg(UnitsType.Millimeters)}");

			this.writeTransform(transform);

			LineType lt = entity.GetActiveLineType();
			if (this.drawableLineType(lt))
			{
				this.writeDashes(lt, this.getPointSize(entity));
			}
		}

		private void writeHatch(Hatch hatch, Transform transform)
		{
			this.WriteStartElement("g");

			var patternId = hatch.IsSolid ? null : this.writePattern(hatch);

			List<Polyline3D> plines = new List<Polyline3D>();
			foreach (Hatch.BoundaryPath path in hatch.Paths)
			{
				var pline = new Polyline3D(path.GetPoints(this.Configuration.ArcPoints));
				plines.Add(pline);
			}

			this.WriteStartElement("path");

			this.writeEntityHeader(hatch, transform, drawStroke: false);

			this.WriteAttributeString("d", this.createPath(plines));

			this.WriteAttributeString("fill", patternId == null ? this.colorSvg(hatch) : $"url(#{patternId})");

			this.WriteEndElement();

			this.WriteEndElement();
		}

		private void writePatternHeader(string id)
		{
			this.WriteStartElement("pattern");

			this.WriteAttributeString("id", id);
			this.WriteAttributeString("patternUnits", "userSpaceOnUse");
		}

		private string writePatternHeader(Hatch hatch)
		{
			string id = $"hatch_{this._patternId++}_pattern";

			this.WriteStartElement("pattern");

			this.WriteAttributeString("id", id);
			this.WriteAttributeString("patternUnits", "userSpaceOnUse");

			return id;
		}

		private string writeSolidPattern(Hatch hatch)
		{
			string id = this.writePatternHeader(hatch);

			this.WriteAttributeString("width", "100%");
			this.WriteAttributeString("height", "100%");

			this.WriteStartElement("rect");

			this.WriteAttributeString("width", "100%");
			this.WriteAttributeString("height", "100%");
			this.WriteAttributeString("fill", this.colorSvg(hatch));

			//rect
			this.WriteEndElement();

			//pattern
			this.WriteEndElement();

			return id;
		}

		private string writePattern(Hatch hatch)
		{
			if (hatch.IsSolid)
			{
				return this.writeSolidPattern(hatch);
			}

			Dictionary<string, BoundingBox> patterns = new();
			foreach (var item in hatch.Pattern.Lines)
			{
				var i = $"hatch_{this._patternId++}_line";
				patterns.Add(i, new BoundingBox(XYZ.Zero, new XYZ(item.LineOffset, item.LineOffset, 0)));

				//Each line works individually repeating itself every offset
				this.writePatternHeader(i);
				this.WriteAttributeString("width", item.LineOffset.ToSvg(this.Units));
				this.WriteAttributeString("height", item.LineOffset.ToSvg(this.Units));

				this.writeTransform(name: "patternTransform",
					translation: item.BasePoint.Convert<XYZ>().ToPixelSize(this.Units));
				//rotation: -item.Angle);

				this.WriteStartElement("line");

				//Direction of the line
				var length = item.Offset.GetLength();
				double x = MathHelper.Cos(item.Angle) * 10;
				double y = MathHelper.Sin(item.Angle) * 10;

				//Offset -> is the size of the line box

				//Add BasePoint
				this.WriteAttributeString("x1", 0.0d.ToSvg(this.Units));
				this.WriteAttributeString("y1", 0.0d.ToSvg(this.Units));
				this.WriteAttributeString("x2", x.ToSvg(this.Units));
				this.WriteAttributeString("y2", y.ToSvg(this.Units));

				//Rotate the pattern after line
				//this.WriteAttributeString("x1", 0.0d.ToSvg(this.Units));
				//this.WriteAttributeString("y1", (item.LineOffset / 2).ToSvg(this.Units));
				//this.WriteAttributeString("x2", 1.0d.ToSvg(this.Units));
				//this.WriteAttributeString("y2", (item.LineOffset / 2).ToSvg(this.Units));

				this.WriteAttributeString("stroke", this.colorSvg(hatch));
				this.WriteAttributeString("stroke-width", $"{this.Configuration.GetLineWeightValue(hatch.GetActiveLineWeightType(), this.Units).ToSvg(UnitsType.Millimeters)}");

				if (item.DashLengths.Any())
				{
					this.writeDashes(item.DashLengths);
				}

				//Line
				this.WriteEndElement();

				if (false)
				{
					this.WriteStartElement("rect");
					this.WriteAttributeString("width", item.LineOffset.ToSvg(this.Units));
					this.WriteAttributeString("height", item.LineOffset.ToSvg(this.Units));
					this.WriteAttributeString("fill", $"none");
					this.WriteAttributeString("stroke", $"red");
					this.WriteEndElement();
				}

				//Pattern
				this.WriteEndElement();
			}

			string id = this.writePatternHeader(hatch);
			var width = patterns.Values.Max(w => w.LengthX);
			var height = patterns.Values.Max(w => w.LengthY);

			this.WriteAttributeString("width", width.ToSvg(this.Units));
			this.WriteAttributeString("height", height.ToSvg(this.Units));

			foreach (var item in patterns)
			{
				this.WriteStartElement("rect");
				this.WriteAttributeString("width", item.Value.LengthX.ToSvg(this.Units));
				this.WriteAttributeString("height", item.Value.LengthY.ToSvg(this.Units));
				this.WriteAttributeString("fill", $"url(#{item.Key})");
				this.WriteEndElement();
			}

			//pattern
			this.WriteEndElement();

			return id;
		}

		private void writeInsert(Insert insert, Transform transform)
		{
			if (insert.Block == null || !this._activeBlocks.Add(insert.Block)) return;
			this.WriteStartElement("g"); this.writeTransform(transform);
			this.WriteStartElement("g"); this.writeTransform(insert.GetTransform());
			var parentColor = this._insertColor; var parentPath = this._insertPath;
			this._insertColor = this.resolveColor(insert);
			this._insertPath = parentPath.Length == 0 ? insert.Handle.ToString("X") : parentPath + "/" + insert.Handle.ToString("X");
			try
			{
				var tags = new HashSet<string>(insert.Attributes.Select(a => a.Tag), StringComparer.OrdinalIgnoreCase);
				bool reusable = !this.Configuration.WriteObjectIds && insert.Attributes.Count == 0
					&& insert.Block.Entities.Any() && insert.Block.Entities.All(e => e is Hatch hatch && hatch.IsSolid && hatch.Color.IsTrueColor);
				if (reusable)
				{
					if (!this._blockSymbols.TryGetValue(insert.Block, out string id))
					{
						id = "cad_block_" + this._blockSymbols.Count;
						this._blockSymbols.Add(insert.Block, id);
						this.WriteStartElement("defs"); this.WriteStartElement("g"); this.WriteAttributeString("id", id);
						foreach (var entity in insert.Block.Entities) this.writeEntity(entity);
						this.WriteEndElement(); this.WriteEndElement();
					}
					this.WriteStartElement("use"); this.WriteAttributeString("href", "#" + this._blockSymbols[insert.Block]); this.WriteEndElement();
				}
				else
				{
				foreach (var entity in insert.Block.Entities)
				{
					if (entity is AttributeDefinition definition && (definition.Flags.HasFlag(AttributeFlags.Hidden) || tags.Contains(definition.Tag))) continue;
					this.writeEntity(entity);
				}
				}
				this.WriteEndElement();
				foreach (var attribute in insert.Attributes.Where(a => !a.Flags.HasFlag(AttributeFlags.Hidden))) this.writeEntity(attribute);
			}
			finally { this._insertColor = parentColor; this._insertPath = parentPath; this._activeBlocks.Remove(insert.Block); }
			this.WriteEndElement();
		}

		private void writeLeader(Leader leader, Transform transform)
		{
			if (leader.Vertices.Count < 2) return;
			IEnumerable<XYZ> points = leader.Vertices;
			if (leader.PathType == LeaderPathType.Spline)
			{
				var spline = new Spline(); spline.FitPoints.AddRange(leader.Vertices);
				spline.UpdateFromFitPoints(); points = spline.PolygonalVertexes(this.Configuration.ArcPoints);
			}
			this.WriteStartElement("polyline"); this.writeEntityHeader(leader, transform);
			this.WriteAttributeString("points", this.svgPoints(points, transform)); this.WriteAttributeString("fill", "none"); this.WriteEndElement();
			if (!leader.ArrowHeadEnabled) return;
			var tip = leader.Vertices[0]; var next = leader.Vertices.FirstOrDefault(p => p.X != tip.X || p.Y != tip.Y);
			double length = Math.Sqrt((next.X - tip.X) * (next.X - tip.X) + (next.Y - tip.Y) * (next.Y - tip.Y));
			if (length == 0) return;
			double size = leader.Style.ArrowSize * leader.Style.ScaleFactor;
			double dx = (next.X - tip.X) / length * size, dy = (next.Y - tip.Y) / length * size;
			var corners = new[] { tip, new XYZ(tip.X + dx - dy / 3, tip.Y + dy + dx / 3, 0), new XYZ(tip.X + dx + dy / 3, tip.Y + dy - dx / 3, 0) };
			this.WriteStartElement("polygon"); this.writeEntityHeader(leader, transform, false);
			this.WriteAttributeString("points", this.svgPoints(corners, transform)); this.WriteAttributeString("fill", this.colorSvg(leader)); this.WriteEndElement();
		}

		private void writeLine(Line line, Transform transform)
		{
			this.WriteStartElement("line");

			this.writeEntityHeader(line, transform);

			this.WriteAttributeString("x1", line.StartPoint.X.ToSvg(this.Units));
			this.WriteAttributeString("y1", line.StartPoint.Y.ToSvg(this.Units));
			this.WriteAttributeString("x2", line.EndPoint.X.ToSvg(this.Units));
			this.WriteAttributeString("y2", line.EndPoint.Y.ToSvg(this.Units));

			this.WriteEndElement();
		}

		private void writePoint(Point point, Transform transform)
		{
			this.WriteStartElement("circle");

			this.writeEntityHeader(point, transform);

			this.WriteAttributeString("r", this.Configuration.PointRadius, UnitsType.Unitless);
			this.WriteAttributeString("cx", point.Location.X);
			this.WriteAttributeString("cy", point.Location.Y);

			this.WriteAttributeString("fill", this.colorSvg(point));

			this.WriteEndElement();
		}

		private void writePolyline(IPolyline polyline, Transform transform)
		{
			if (polyline.IsClosed)
			{
				this.WriteStartElement("polygon");
			}
			else
			{
				this.WriteStartElement("polyline");
			}

			this.writeEntityHeader(polyline, transform);

			string pts = this.svgPoints(polyline.GetPoints<XY>(this.Configuration.ArcPoints), transform);

			this.WriteAttributeString("points", pts);
			this.WriteAttributeString("fill", "none");

			this.WriteEndElement();
		}

		private void writeText(IText text, Transform transform)
		{
			XYZ insert;

			if (text is TextEntity lineText
				&& (lineText.HorizontalAlignment != TextHorizontalAlignment.Left
				|| lineText.VerticalAlignment != TextVerticalAlignmentType.Baseline)
				&& !(lineText.HorizontalAlignment == TextHorizontalAlignment.Fit
				|| lineText.HorizontalAlignment == TextHorizontalAlignment.Aligned))
			{
				insert = lineText.AlignmentPoint;
			}
			else
			{
				insert = text.InsertPoint;
			}

			this.WriteStartElement("g");
			this.writeTransform(transform);

			this.WriteStartElement("text");

			this.writeTransform(translation: insert.ToPixelSize(this.Units), scale: new XYZ(1, -1, 0), rotation: text.Rotation != 0 ? text.Rotation : null);

			this.WriteAttributeString("fill", this.colorSvg(text));

			this.WriteAttributeString("font-size", text.Height.ToSvg(this.Units) + (this.Units == UnitsType.Unitless ? "px" : ""));
			if (text.Style.TrueType.HasFlag(FontFlags.Bold)) this.WriteAttributeString("font-weight", "bold");
			if (text.Style.TrueType.HasFlag(FontFlags.Italic)) this.WriteAttributeString("font-style", "italic");
			this.WriteAttributeString("font-family", Path.GetFileNameWithoutExtension(text.Style.Filename));

			switch (text)
			{
				case MText mtext:
					switch (mtext.AttachmentPoint)
					{
						case AttachmentPointType.TopLeft:
							this.WriteAttributeString("alignment-baseline", "hanging");
							this.WriteAttributeString("text-anchor", "start");
							break;
						case AttachmentPointType.TopCenter:
							this.WriteAttributeString("alignment-baseline", "hanging");
							this.WriteAttributeString("text-anchor", "middle");
							break;
						case AttachmentPointType.TopRight:
							this.WriteAttributeString("alignment-baseline", "hanging");
							this.WriteAttributeString("text-anchor", "end");
							break;
						case AttachmentPointType.MiddleLeft:
							this.WriteAttributeString("alignment-baseline", "middle");
							this.WriteAttributeString("text-anchor", "start");
							break;
						case AttachmentPointType.MiddleCenter:
							this.WriteAttributeString("alignment-baseline", "middle");
							this.WriteAttributeString("text-anchor", "middle");
							break;
						case AttachmentPointType.MiddleRight:
							this.WriteAttributeString("alignment-baseline", "middle");
							this.WriteAttributeString("text-anchor", "end");
							break;
						case AttachmentPointType.BottomLeft:
							this.WriteAttributeString("alignment-baseline", "baseline");
							this.WriteAttributeString("text-anchor", "start");
							break;
						case AttachmentPointType.BottomCenter:
							this.WriteAttributeString("alignment-baseline", "baseline");
							this.WriteAttributeString("text-anchor", "middle");
							break;
						case AttachmentPointType.BottomRight:
							this.WriteAttributeString("alignment-baseline", "baseline");
							this.WriteAttributeString("text-anchor", "end");
							break;
						default:
							break;
					}

					foreach (var item in mtext.GetPlainTextLines())
					{
						this.WriteStartElement("tspan");
						this.WriteAttributeString("x", 0);
						this.WriteAttributeString("dy", "1em");
						this.WriteString(item);
						this.WriteEndElement();
					}

					//Line to avoid the strange offset at the end
					this.WriteStartElement("tspan");
					this.WriteAttributeString("x", 0);
					this.WriteAttributeString("dy", "1em");
					this.WriteAttributeString("visibility", "hidden");
					this.WriteString(".");
					this.WriteEndElement();
					break;
				case TextEntity textEntity:

					switch (textEntity.HorizontalAlignment)
					{
						case TextHorizontalAlignment.Left:
							this.WriteAttributeString("text-anchor", "start");
							break;
						case TextHorizontalAlignment.Middle:
						case TextHorizontalAlignment.Center:
							this.WriteAttributeString("text-anchor", "middle");
							break;
						case TextHorizontalAlignment.Right:
							this.WriteAttributeString("text-anchor", "end");
							break;
					}

					switch (textEntity.VerticalAlignment)
					{
						case TextVerticalAlignmentType.Baseline:
						case TextVerticalAlignmentType.Bottom:
							this.WriteAttributeString("alignment-baseline", "baseline");
							break;
						case TextVerticalAlignmentType.Middle:
							this.WriteAttributeString("alignment-baseline", "middle");
							break;
						case TextVerticalAlignmentType.Top:
							this.WriteAttributeString("alignment-baseline", "hanging");
							break;
					}

					this.WriteString(text.Value);
					break;
			}

			this.WriteEndElement();
			this.WriteEndElement();
		}

		private void writeSolid(Solid solid, Transform transform)
		{
			this.WriteStartElement("polygon");

			this.writeEntityHeader(solid, transform);

			string pts = this.svgPoints([solid.FirstCorner, solid.SecondCorner, solid.ThirdCorner, solid.FourthCorner], transform);
			this.WriteAttributeString("points", pts);
			this.WriteAttributeString("fill", this.colorSvg(solid));

			this.WriteEndElement();
		}

		private void writeSpline(Spline spline, Transform transform)
		{
			spline.UpdateFromFitPoints();
			this.writeEntityAsPath(spline, transform, spline.PolygonalVertexes(this.Configuration.ArcPoints));
		}

		private void writeTransform(Transform transform)
		{
			var m = transform.Matrix;
			var values = new[] { m.M00, m.M01, m.M10, m.M11, m.M30.ToPixelSize(this.Units), m.M31.ToPixelSize(this.Units) };
			this.WriteAttributeString("transform", "matrix(" + string.Join(",", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + ")");
		}

		private void writeTransform(string name = "transform", XYZ? translation = null, XYZ? scale = null, double? rotation = null)
		{
			StringBuilder sb = new StringBuilder();

			if (translation.HasValue)
			{
				var t = translation.Value;

				sb.Append($"translate(");
				sb.Append($"{t.X.ToString(CultureInfo.InvariantCulture)},");
				sb.Append($"{t.Y.ToString(CultureInfo.InvariantCulture)})");
			}

			if (scale.HasValue)
			{
				var s = scale.Value;

				sb.Append($"scale(");
				sb.Append($"{s.X.ToString(CultureInfo.InvariantCulture)},");
				sb.Append($"{s.Y.ToString(CultureInfo.InvariantCulture)})");
			}

			if (rotation.HasValue)
			{
				var r = -MathHelper.RadToDeg(rotation.Value);

				sb.Append($"rotate(");
				sb.Append($"{r.ToString(CultureInfo.InvariantCulture)})");
			}

			if (sb.ToString().IsNullOrEmpty())
			{
				return;
			}

			this.WriteAttributeString(name, sb.ToString());
		}
	}
}