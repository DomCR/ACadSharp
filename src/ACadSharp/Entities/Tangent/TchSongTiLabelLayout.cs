using ACadSharp.Tables;
using CSMath;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ACadSharp.Entities.Tangent
{
	/// <summary>Outline and advance measurements in the original font's design units.</summary>
	public sealed class TchGlyphMeasure
	{
		public int Advance { get; }
		public int? XMin { get; }
		public int? XMax { get; }
		public int? YMin { get; }
		public int? YMax { get; }

		public TchGlyphMeasure(int advance, int? xMin, int? xMax, int? yMin, int? yMax)
		{
			Advance = advance;
			XMin = xMin;
			XMax = xMax;
			YMin = yMin;
			YMax = yMax;
		}
	}

	/// <summary>Places standard text for the plan annotation layout using SongTi outline metrics.</summary>
	public static class TchSongTiLabelLayout
	{
		private const double LayoutHeight = 237;
		private const double CadTextHeight = 179;
		private const double LatinHeightLimit = 175;
		private const double TextGapFraction = 0.3;

		/// <summary>Creates labels and, for a coordinate annotation, its computed landing.</summary>
		public static IReadOnlyList<Entity> Create(TchEntity source, TextStyle style, Func<char, TchGlyphMeasure> glyph)
		{
			var data = source.PlanAnnotation;
			double height = data == null ? 0 : data.DrawingScale * data.NominalTextHeight;
			if (style == null || height <= 0 || double.IsNaN(height) || double.IsInfinity(height))
				return Array.Empty<Entity>();

			var rows = new[] { data.UpperText, data.LowerText };
			var metrics = rows.Select(text => string.IsNullOrEmpty(text) ? null : Measure(text, glyph)).ToArray();
			if (rows.Where((text, i) => !string.IsNullOrEmpty(text) && metrics[i] == null).Any())
				return Array.Empty<Entity>();

			double factor = height / LayoutHeight;
			double gap = height * TextGapFraction;
			bool coordinate = source.ObjectName == "TCH_COORD";
			double? landing = data.StoredLandingWidth;
			if (coordinate)
			{
				if (metrics.Any(m => m == null))
					return Array.Empty<Entity>();
				double width = data.ManualCoordinateWidth.HasValue
					? data.ManualCoordinateWidth.Value * data.DrawingScale
					: 1.1 * factor * metrics.Max(m => m.InkWidth);
				landing = data.Elbow.X < data.Anchor.X ? -width : width;
			}
			if (!landing.HasValue || double.IsNaN(landing.Value) || double.IsInfinity(landing.Value))
				return Array.Empty<Entity>();

			double endX = data.Elbow.X + landing.Value;
			var output = new List<Entity>();
			if (coordinate)
			{
				var line = new Line
				{
					StartPoint = new XYZ(data.Elbow.X, data.Elbow.Y, 0),
					EndPoint = new XYZ(endX, data.Elbow.Y, 0)
				};
				line.MatchProperties(source);
				output.Add(line);
			}
			for (int i = 0; i < rows.Length; i++)
			{
				var row = metrics[i];
				if (row == null)
					continue;

				AddRow(output, source, style, row, endX, data.Elbow.Y, landing.Value, factor, gap, coordinate, i == 0);
			}
			return output;
		}

		/// <summary>Places the caption above an index pointer landing.</summary>
		public static IReadOnlyList<Entity> CreateIndexCaption(TchEntity source, TchIndexPointerData data, TextStyle style,
			Func<char, TchGlyphMeasure> glyph)
		{
			var output = new List<Entity>();
			if (string.IsNullOrEmpty(data.Caption) || data.CaptionHeight <= 0 || double.IsNaN(data.CaptionHeight)
				|| double.IsInfinity(data.CaptionHeight))
				return output;

			var row = Measure(data.Caption, glyph);
			if (row != null)
				AddRow(output, source, style, row, data.Elbow.X + data.LandingWidth, data.Elbow.Y,
					data.LandingWidth, data.CaptionHeight / LayoutHeight, data.CaptionHeight * TextGapFraction, false, true);
			return output;
		}

		/// <summary>Places a right-aligned Tianzheng text using its original baseline.</summary>
		public static IReadOnlyList<Entity> CreateRightAligned(TchText source, TextStyle style, Func<char, TchGlyphMeasure> glyph)
		{
			var result = new List<Entity>();
			var row = Measure(source.Value, glyph);
			if (row == null)
				return result;

			double factor = source.Height / LayoutHeight;
			double x = source.InsertionPoint.X - row.LayoutWidth * factor;
			foreach (var run in row.Runs)
			{
				var text = new TextEntity
				{
					Value = run.Text,
					InsertPoint = new XYZ(x, source.InsertionPoint.Y, source.InsertionPoint.Z),
					Height = CadTextHeight * factor,
					WidthFactor = style.Width
				};
				text.MatchProperties(source);
				text.Style = style;
				text.Color = new Color(7);
				result.Add(text);
				x += run.Advance * factor;
			}
			return result;
		}

		/// <summary>Places the level value over its marker using SongTi outline width.</summary>
		public static TextEntity CreateElevationLabel(TchElevation source, TextStyle style, Func<char, TchGlyphMeasure> glyph)
		{
			if (!(source.NativeMarker is { } marker))
				return null;
			var row = Measure(source.Level, glyph);
			if (row == null || row.Runs.Count != 1)
				return null;
			double factor = marker.Height / LayoutHeight;
			double x = source.Position.X + marker.TextShift - row.InkWidth * factor * 0.4 - 0.3 * marker.Scale;
			if (marker.Reverse)
				x += 6 * marker.Scale / LayoutHeight;
			var text = new TextEntity { Value = source.Level, Height = CadTextHeight * factor, WidthFactor = style.Width,
				InsertPoint = new XYZ(x, source.Position.Y + marker.Rise, source.Position.Z) };
			text.MatchProperties(source);
			text.Style = style;
			text.Color = new Color(7);
			return text;
		}

		private static void AddRow(List<Entity> output, TchEntity source, TextStyle style, Row row,
			double endX, double elbowY, double landing, double factor, double gap, bool coordinate, bool upper)
		{
			double width = (coordinate ? row.InkWidth : row.LayoutWidth) * factor;
			double x = endX + (coordinate ? (landing > 0 ? -width : 0)
				: (landing > 0 ? -gap - width : gap));
			double bottomHeight = coordinate ? LatinHeightLimit
				: row.IsLatin ? Math.Min(row.PositiveHeight, LatinHeightLimit) : row.PositiveHeight;
			double y = elbowY + (upper ? gap - Math.Min(0, row.YMin) * factor : -gap - bottomHeight * factor);

			foreach (var run in row.Runs)
			{
				var text = new TextEntity
				{
					Value = run.Text,
					InsertPoint = new XYZ(x, y, 0),
					Height = CadTextHeight * factor,
					WidthFactor = style.Width
				};
				text.MatchProperties(source);
				text.Style = style;
				text.Color = new Color(7);
				output.Add(text);
				x += run.Advance * factor;
			}
		}

		private static Row Measure(string value, Func<char, TchGlyphMeasure> lookup)
		{
			var row = new Row();
			int advance = 0;
			int first = 0;
			while (first < value.Length)
			{
				bool latin = value[first] < 128;
				int end = first + 1;
				while (end < value.Length && (value[end] < 128) == latin)
					end++;
				var run = new Run { Text = value.Substring(first, end - first) };
				int runMin = int.MaxValue;
				foreach (char ch in run.Text)
				{
					var measure = lookup(ch);
					if (measure == null)
						return null;
					if (measure.XMin.HasValue)
					{
						runMin = Math.Min(runMin, run.Advance + measure.XMin.Value);
						row.XMin = Math.Min(row.XMin, advance + run.Advance + measure.XMin.Value);
						row.XMax = Math.Max(row.XMax, advance + run.Advance + measure.XMax.Value);
						row.YMin = Math.Min(row.YMin, measure.YMin.Value);
						row.YMax = Math.Max(row.YMax, measure.YMax.Value);
					}
					run.Advance += measure.Advance;
				}
				if (runMin != int.MaxValue)
					row.LastRunMin = runMin;
				row.IsLatin &= latin;
				row.Runs.Add(run);
				advance += run.Advance;
				first = end;
			}
			return row.XMin == int.MaxValue ? null : row;
		}

		private sealed class Run
		{
			public string Text;
			public int Advance;
		}

		private sealed class Row
		{
			public int XMin = int.MaxValue;
			public int XMax = int.MinValue;
			public int YMin = int.MaxValue;
			public int YMax = int.MinValue;
			public int LastRunMin;
			public bool IsLatin = true;
			public readonly List<Run> Runs = new List<Run>();
			public int InkWidth => XMax - XMin;
			public int LayoutWidth => XMax - LastRunMin;
			public int PositiveHeight => Math.Max(0, YMax) - Math.Max(0, YMin);
		}
	}
}
