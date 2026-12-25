using ACadSharp.Objects;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal class CadCellStyleMapTemplate : CadTemplate<CellStyleMap>
{
	public List<CadTableStyleTemplate.CadCellStyleTemplate> Styles { get; } = new();
	public CadTableStyleTemplate.CadCellStyleTemplate Current => this.Styles.Count == 0 ? null : this.Styles[this.Styles.Count - 1];
	public CadCellStyleMapTemplate() : base(new CellStyleMap()) { }
	public void AddEntry()
	{
		var style = new TableStyle.CellStyle();
		this.CadObject.CellStyles.Add(style);
		this.Styles.Add(new CadTableStyleTemplate.CadCellStyleTemplate(style));
	}
	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);
		foreach (var template in this.Styles) template.Build(builder);
	}
}
