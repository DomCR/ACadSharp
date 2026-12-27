using ACadSharp.IO.DWG.Tangent;
using CSMath;
using System;
using System.Collections.Generic;

namespace ACadSharp.Entities.Tangent
{
	/// <summary>Geometry and label values encoded by a Tianzheng index pointer.</summary>
	public sealed class TchIndexPointerData
	{
		public XY Anchor { get; private set; }
		public XY Elbow { get; private set; }
		public double Radius { get; private set; }
		public double LandingWidth { get; private set; }
		public double AnchorRadius { get; private set; }
		public double CaptionHeight { get; private set; }
		public string Caption { get; private set; }
		public IReadOnlyList<(string Upper, string Lower)> Labels { get; private set; }

		public XY GetLabelCenter(int index)
		{
			double direction = Math.Sign(this.LandingWidth);
			return new XY(this.Elbow.X + this.LandingWidth + direction * (1 + 2.0 * index) * this.Radius, this.Elbow.Y);
		}

		public IEnumerable<Entity> CreateGeometry(TchEntity source)
		{
			yield return Line(source, this.Elbow, new XY(this.Elbow.X + this.LandingWidth, this.Elbow.Y));
			double dx = this.Elbow.X - this.Anchor.X;
			double dy = this.Elbow.Y - this.Anchor.Y;
			double distance = Math.Sqrt(dx * dx + dy * dy);
			double trim = distance > this.AnchorRadius ? this.AnchorRadius / distance : 0;
			yield return Line(source, new XY(this.Anchor.X + dx * trim, this.Anchor.Y + dy * trim), this.Elbow);

			var anchor = new LwPolyline { IsClosed = true };
			anchor.MatchProperties(source);
			anchor.Vertices.Add(new LwPolyline.Vertex(this.Anchor.X + this.AnchorRadius, this.Anchor.Y) { Bulge = 1 });
			anchor.Vertices.Add(new LwPolyline.Vertex(this.Anchor.X - this.AnchorRadius, this.Anchor.Y) { Bulge = 1 });
			yield return anchor;

			for (int i = 0; i < this.Labels.Count; i++)
			{
				XY center = this.GetLabelCenter(i);
				var circle = new Circle { Center = new XYZ(center.X, center.Y, 0), Radius = this.Radius };
				circle.MatchProperties(source);
				yield return circle;
				yield return Line(source, new XY(center.X + this.Radius, center.Y), new XY(center.X - this.Radius, center.Y));
			}
		}

		public static TchIndexPointerData Read(TchEntity source)
		{
			byte[] bytes = source.RawData;
			long strings = source.StringStreamOffset;
			if (source.ObjectName != "TCH_INDEXPOINTER" || bytes == null || strings < 650 || source.Properties?.IsComplete != true)
				return null;

			try
			{
				var text = new TchStreamReader(bytes, strings);
				bool afterMap = false;
				bool found = false;
				for (int i = 0; i < 24; i++)
				{
					string value = text.ReadCipherString();
					if (afterMap && Guid.TryParse(value, out _))
					{
						found = true;
						break;
					}
					afterMap |= value == "TDBXDATAMAP_BLOCK_END_";
				}
				if (!found)
					return null;

				var labels = new List<(string, string)> { (text.ReadCipherString(), text.ReadCipherString()) };
				string caption = text.ReadCipherString();
				text.ReadCipherString(); // Reserved secondary caption.
				string secondLower = text.ReadCipherString();
				if (secondLower.Length > 0)
					labels.Add((text.ReadCipherString(), secondLower));

				double scale = new TchStreamReader(bytes, 8).ReadBitDouble();
				var points = new TchStreamReader(bytes, strings - 558);
				var result = new TchIndexPointerData
				{
					Anchor = new XY(points.ReadRawDouble(), points.ReadRawDouble()),
					Elbow = new XY(points.ReadRawDouble(), points.ReadRawDouble()),
					Radius = new TchStreamReader(bytes, strings - 300).ReadRawDouble() * scale,
					LandingWidth = new TchStreamReader(bytes, strings - 234).ReadRawDouble() * scale,
					AnchorRadius = new TchStreamReader(bytes, strings - 168).ReadRawDouble() / 2,
					CaptionHeight = new TchStreamReader(bytes, strings - 650).ReadRawDouble() * scale,
					Caption = caption,
					Labels = labels.AsReadOnly()
				};
				return Finite(result.Anchor.X) && Finite(result.Anchor.Y) && Finite(result.Elbow.X) && Finite(result.Elbow.Y)
					&& Finite(result.Radius) && result.Radius > 0 && Finite(result.AnchorRadius) && result.AnchorRadius > 0
					&& Finite(result.LandingWidth) && result.LandingWidth != 0 ? result : null;
			}
			catch (InvalidOperationException)
			{
				return null;
			}
		}

		private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

		private static Line Line(TchEntity source, XY a, XY b)
		{
			var line = new Line { StartPoint = new XYZ(a.X, a.Y, 0), EndPoint = new XYZ(b.X, b.Y, 0) };
			line.MatchProperties(source);
			return line;
		}
	}
}
