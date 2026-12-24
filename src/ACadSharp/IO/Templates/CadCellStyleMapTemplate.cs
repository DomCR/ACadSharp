using ACadSharp.Objects;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal sealed class CadCellStyleMapTemplate : CadTemplate<CellStyleMap>
{
	public List<CadTableStyleTemplate.CadCellStyleTemplate> Styles { get; } = new();

	public CadCellStyleMapTemplate() : base(new CellStyleMap()) { }

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);
		foreach (var item in this.Styles)
		{
			item.Build(builder);
			item.CellStyle.Owner = this.CadObject;
			this.CadObject.Styles.Add(item.CellStyle);
		}
	}
}
