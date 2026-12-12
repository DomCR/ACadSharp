using ACadSharp.Entities;
using ACadSharp.Tables;
using System.Linq;

namespace ACadSharp.IO.Templates
{
	internal class CadShapeTemplate : CadEntityTemplate
	{
		public ushort? ShapeIndex { get; set; }

		public ulong? ShapeFileHandle { get; set; }

		public string ShapeFileName { get; set; }

		public CadShapeTemplate(Shape shape) : base(shape) { }

		protected override void build(CadDocumentBuilder builder)
		{
			base.build(builder);

			Shape shape = this.CadObject as Shape;

			if (this.ShapeFileHandle == null)
			{
				//Only the entities were read: there are no styles to look in
				if (builder.DocumentToBuild.TextStyles == null)
				{
					return;
				}

				//DXF: group 2 is the shape name and the style is not referenced. A style of that name is kept for files
				//that stored the style name there; otherwise a single shape file style is the one holding the shape.
				if (!string.IsNullOrEmpty(this.ShapeFileName)
					&& builder.TryGetTableEntry(this.ShapeFileName, out TextStyle named) && named.IsShapeFile)
				{
					shape.ShapeStyle = named;
				}
				else
				{
					var shapeFiles = builder.DocumentToBuild.TextStyles.Where(s => s.IsShapeFile).Take(2).ToList();
					if (shapeFiles.Count == 1)
					{
						shape.ShapeStyle = shapeFiles[0];
					}
				}

				return;
			}

			if (this.getTableReference(builder, this.ShapeFileHandle, this.ShapeFileName, out TextStyle text))
			{
				if (text.IsShapeFile)
				{
					shape.ShapeStyle = text;
				}
				else
				{
					builder.Notify($"Shape style {this.ShapeFileHandle} | {this.ShapeFileName} not found", NotificationType.Warning);
				}
			}
		}
	}
}
