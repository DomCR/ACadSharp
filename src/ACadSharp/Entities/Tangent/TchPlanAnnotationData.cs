using ACadSharp.IO.DWG.Tangent;
using CSMath;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ACadSharp.Entities.Tangent
{
	/// <summary>
	/// Decoded control points and text for the supported plan annotation records.
	/// </summary>
	public sealed class TchPlanAnnotationData
	{
		public XY Anchor { get; }
		public XY Elbow { get; }
		public double? StoredLandingWidth { get; }
		public double? DotDiameter { get; }
		public double DrawingScale { get; private set; }
		public double NominalTextHeight { get; private set; }
		public double? ManualCoordinateWidth { get; private set; }
		public IReadOnlyList<XY> IntermediatePoints { get; }
		public string UpperText { get; }
		public string LowerText { get; }

		private TchPlanAnnotationData(XY anchor, XY elbow, string upperText, string lowerText, IReadOnlyList<XY> intermediatePoints, double? storedLandingWidth, double? dotDiameter)
		{
			this.Anchor = anchor;
			this.Elbow = elbow;
			this.UpperText = upperText;
			this.LowerText = lowerText;
			this.IntermediatePoints = intermediatePoints;
			this.StoredLandingWidth = storedLandingWidth;
			this.DotDiameter = dotDiameter;
		}

		/// <summary>Creates the ordinary line entities from each anchor to the shared elbow.</summary>
		/// <remarks>The landing, label, and end symbols are separate parts of the annotation.</remarks>
		public IEnumerable<Line> CreateLeaderLines(TchEntity source)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!ReferenceEquals(source.PlanAnnotation, this))
				throw new ArgumentException("These annotation fields belong to another entity.", nameof(source));

			yield return CreateLine(source, this.Anchor, this.Elbow);
			foreach (XY point in this.IntermediatePoints)
				yield return CreateLine(source, point, this.Elbow);
		}

		/// <summary>Creates the landing when its signed width is stored in the record.</summary>
		public Line CreateStoredLanding(TchEntity source) => this.StoredLandingWidth is double width
			? CreateLine(source, this.Elbow, new XY(this.Elbow.X + width, this.Elbow.Y))
		: null;

		/// <summary>Creates the closed, wide polylines for the stored round end-marker type.</summary>
		public IEnumerable<LwPolyline> CreateDotMarkers(TchEntity source)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));
			if (!ReferenceEquals(source.PlanAnnotation, this))
				throw new ArgumentException("These annotation fields belong to another entity.", nameof(source));
			if (!(this.DotDiameter is double diameter))
				yield break;

			foreach (var line in this.CreateLeaderLines(source))
			{
				double dx = line.EndPoint.X - line.StartPoint.X;
				double dy = line.EndPoint.Y - line.StartPoint.Y;
				double length = Math.Sqrt(dx * dx + dy * dy);
				if (length == 0)
					continue;

				double radius = diameter / 2;
				double x = dx / length * radius;
				double y = dy / length * radius;
				var dot = new LwPolyline { IsClosed = true };
				dot.MatchProperties(source);
				dot.Vertices.Add(CreateDotVertex(line.StartPoint.X - x, line.StartPoint.Y - y, diameter));
				dot.Vertices.Add(CreateDotVertex(line.StartPoint.X + x, line.StartPoint.Y + y, diameter));
				yield return dot;
			}
		}

		private static LwPolyline.Vertex CreateDotVertex(double x, double y, double diameter)
		{
			return new LwPolyline.Vertex(x, y) { Bulge = 1, StartWidth = diameter, EndWidth = diameter };
		}

		private static Line CreateLine(TchEntity source, XY anchor, XY end)
		{
			var line = new Line
			{
				StartPoint = new XYZ(anchor.X, anchor.Y, 0),
				EndPoint = new XYZ(end.X, end.Y, 0)
			};
			line.MatchProperties(source);
			return line;
		}

		internal static TchPlanAnnotationData Read(TchEntity entity)
		{
			byte[] data = entity.RawData;
			if (data == null || entity.Properties?.IsComplete != true)
				return null;

			switch (entity.ObjectName)
			{
				case "TCH_COORD" when entity.StringStreamOffset == 856 && data.Length == 294:
					return ReadCoordinate(data);
				case "TCH_MULTILEADER" when entity.StringStreamOffset >= 772 && entity.StringStreamOffset <= 1604
					&& (entity.StringStreamOffset - 772) % 64 == 0
					&& HasLeaderMarker(data, (int)entity.StringStreamOffset):
					return ReadLeader(data, (int)entity.StringStreamOffset);
				default:
					return null;
			}
		}

		private static bool HasLeaderMarker(byte[] data, int stringOffset)
		{
			// Read the exact first DWG string. The general property scanner can attach
			// bits preceding this string to its heuristic result.
			try
			{
				return new TchStreamReader(data, stringOffset).ReadCipherString() == "线下文字页宽";
			}
			catch (InvalidOperationException)
			{
				return false;
			}
		}

		private static TchPlanAnnotationData ReadLeader(byte[] data, int stringOffset)
		{
			int textOffset = stringOffset + 1480;
			int shift = stringOffset % 128 == 4 ? -64 : 0;
			if ((long)data.Length * 8 < textOffset + 2)
				return null;

			try
			{
				double scale = new TchStreamReader(data, 8).ReadBitDouble();
				if (!IsFinite(scale) || scale <= 0)
					return null;
				var text = new TchStreamReader(data, textOffset);
				string upper = text.ReadCipherString();
				string lower = text.ReadCipherString();
				if (!IsLabel(upper) || !IsLabel(lower) || upper.Length + lower.Length == 0)
					return null;

				var points = new List<XY>();
				var anchor = ReadPoint(data, 418 + shift);
				for (int offset = 696 + shift; offset <= stringOffset - 140; offset += 128)
				{
					var repeatedAnchor = ReadPoint(data, offset);
					if (anchor.X != repeatedAnchor.X || anchor.Y != repeatedAnchor.Y)
						continue;
					for (int pointOffset = 546 + shift; pointOffset < offset - 150; pointOffset += 128)
						points.Add(ReadPoint(data, pointOffset));
					var result = ReadPoints(data, 418 + shift, 208 + shift, upper, lower, points.AsReadOnly(),
						ReadDouble(data, 338 + shift) * scale,
						ReadDouble(data, offset - 148) == 3.0 ? scale * 0.4 : (double?)null);
					if (result != null)
					{
						result.DrawingScale = scale;
						result.NominalTextHeight = ReadDouble(data, 116 + shift);
					}
					return result;
				}
				return null;
			}
			catch (InvalidOperationException)
			{
				return null;
			}
		}

		private static TchPlanAnnotationData ReadCoordinate(byte[] data)
		{
			var anchor = ReadPoint(data, 196);
			var coordinate = ReadPoint(data, 324);
			if (!IsFinite(coordinate.X) || !IsFinite(coordinate.Y)
				|| Math.Abs(coordinate.X - anchor.X / 1000) > 1e-8
				|| Math.Abs(coordinate.Y - anchor.Y / 1000) > 1e-8)
				return null;

			var result = ReadPoints(data, 196, 452,
				"X=" + coordinate.Y.ToString("F3", CultureInfo.InvariantCulture),
				"Y=" + coordinate.X.ToString("F3", CultureInfo.InvariantCulture),
				Array.Empty<XY>());
			if (result != null)
			{
				result.DrawingScale = new TchStreamReader(data, 8).ReadBitDouble();
				result.NominalTextHeight = ReadDouble(data, 96);
				double width = ReadDouble(data, 656);
				result.ManualCoordinateWidth = width == 100000 ? (double?)null : width;
			}
			return result;
		}
		private static bool IsLabel(string text)
		{
			foreach (char value in text)
			{
				if (char.IsControl(value) && value != '\n' && value != '\r' && value != '\t')
					return false;
			}
			return true;
		}

		private static TchPlanAnnotationData ReadPoints(byte[] data, int anchorOffset, int elbowOffset,
			string upper, string lower, IReadOnlyList<XY> intermediates, double? storedLandingWidth = null, double? dotDiameter = null)
		{
			var anchor = ReadPoint(data, anchorOffset);
			var elbow = ReadPoint(data, elbowOffset);
			if (!IsFinite(anchor.X) || !IsFinite(anchor.Y) || !IsFinite(elbow.X) || !IsFinite(elbow.Y))
				return null;
			if (storedLandingWidth.HasValue && (!IsFinite(storedLandingWidth.Value) || storedLandingWidth.Value == 0))
				return null;
			return new TchPlanAnnotationData(anchor, elbow, upper, lower, intermediates, storedLandingWidth, dotDiameter);
		}

		private static double ReadDouble(byte[] data, int offset) => new TchStreamReader(data, offset).ReadRawDouble();

		private static XY ReadPoint(byte[] data, int offset)
		{
			var reader = new TchStreamReader(data, offset);
			return new XY(reader.ReadRawDouble(), reader.ReadRawDouble());
		}

		private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
	}
}
