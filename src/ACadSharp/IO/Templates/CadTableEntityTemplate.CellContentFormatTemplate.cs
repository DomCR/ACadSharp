using ACadSharp.Tables;
using static ACadSharp.Objects.TableStyle;

namespace ACadSharp.IO.Templates;

internal partial class CadTableStyleTemplate
{
	internal class CellContentFormatTemplate : ICadTemplate
	{
		public ContentFormat Format { get; }

		public ulong? TextStyleHandle { get; set; }

		public string TextStyleName { get; set; }

		public CellContentFormatTemplate(ContentFormat format)
		{
			this.Format = format;
		}

		public virtual void Build(CadDocumentBuilder builder)
		{
			if (builder.TryGetCadObject(this.TextStyleHandle, out TextStyle textStyle)
				|| builder.TryGetTableEntry(this.TextStyleName, out textStyle))
			{
				this.Format.TextStyle = textStyle;
			}
			else if ((this.TextStyleHandle != null && this.TextStyleHandle != 0) || !string.IsNullOrEmpty(this.TextStyleName))
			{
				builder.Notify($"{typeof(TextStyle).FullName} table reference with handle: {this.TextStyleHandle} | name: {this.TextStyleName} not found for {this.Format.GetType().FullName}", NotificationType.Warning);
			}
		}
	}
}