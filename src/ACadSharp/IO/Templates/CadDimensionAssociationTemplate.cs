using ACadSharp.Entities;
using System.Linq;
using ACadSharp.Objects;

namespace ACadSharp.IO.Templates;

internal partial class CadDimensionAssociationTemplate : CadTemplate<DimensionAssociation>
{
	public ulong? DimensionHandle { get; set; }

	public OsnapPointRefTemplate FirstPointRef { get; set; }

	public OsnapPointRefTemplate FourthPointRef { get; set; }

	public OsnapPointRefTemplate SecondPointRef { get; set; }

	public OsnapPointRefTemplate ThirdPointRef { get; set; }

	public CadDimensionAssociationTemplate() : base(new())
	{
	}

	public CadDimensionAssociationTemplate(DimensionAssociation obj) : base(obj)
	{
	}

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);

		if (builder.TryGetCadObject<Entity>(this.DimensionHandle, out var associated))
		{
			this.CadObject.AssociatedObject = associated;
		}

		if (this.FirstPointRef != null)
		{
			this.CadObject.FirstPointRef = this.FirstPointRef.OsnapPointRef;
			this.FirstPointRef.Build(builder);
		}

		if (this.SecondPointRef != null)
		{
			this.CadObject.SecondPointRef = this.SecondPointRef.OsnapPointRef;
			this.SecondPointRef.Build(builder);
		}

		if (this.ThirdPointRef != null)
		{
			this.CadObject.ThirdPointRef = this.ThirdPointRef.OsnapPointRef;
			this.ThirdPointRef.Build(builder);
		}

		if (this.FourthPointRef != null)
		{
			this.CadObject.FourthPointRef = this.FourthPointRef.OsnapPointRef;
			this.FourthPointRef.Build(builder);
		}

		//A reference to an object that is not in the document would be written as a dangling handle
		if (new[] { this.FirstPointRef, this.SecondPointRef, this.ThirdPointRef, this.FourthPointRef }.Any(r => r != null && r.Unresolved))
		{
			this.CadObject.IsIncomplete = true;
			builder.Notify($"Dimension association {this.CadObject.Handle:X} refers to an object that is not in the document; it will not be written", NotificationType.Warning);
		}
	}
}