using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class SeqendTests
{
	[Fact]
	public void NullTest()
	{
		Polyline2D polyline = new Polyline2D();

		Assert.Null(polyline.Vertices.Seqend);
	}

	[Fact]
	public void CreatedTest()
	{
		Polyline2D polyline = new Polyline2D();
		polyline.Vertices.Add(new Vertex2D());

		Assert.NotNull(polyline.Vertices.Seqend);
		Assert.True(polyline.Vertices.Seqend.Handle == 0);
		Assert.NotEmpty(polyline.Vertices);
	}

	[Fact]
	public void RemovedTest()
	{
		Polyline2D polyline = new Polyline2D();
		polyline.Vertices.Add(new Vertex2D());

		Assert.NotNull(polyline.Vertices.Seqend);
		Assert.True(polyline.Vertices.Seqend.Handle == 0);
		Assert.NotEmpty(polyline.Vertices);

		polyline.Vertices.Clear();  // Empty collection

		Assert.Null(polyline.Vertices.Seqend);
	}

	[Fact]
	public void AddToDocumentTest()
	{
		CadDocument doc = new CadDocument();

		Polyline2D polyline = new Polyline2D();
		polyline.Vertices.Add(new Vertex2D());

		doc.Entities.Add(polyline);

		Assert.False(polyline.Vertices.Seqend.Handle == 0);
		Seqend inner = doc.GetCadObject<Seqend>(polyline.Vertices.Seqend.Handle);
		Assert.NotNull(inner);
	}

	[Fact]
	public void OnSeqendAddedTest()
	{
		CadDocument doc = new CadDocument();

		Polyline2D polyline = new Polyline2D();

		doc.Entities.Add(polyline);

		polyline.Vertices.Add(new Vertex2D());

		Assert.False(polyline.Vertices.Seqend.Handle == 0);
		Assert.True(doc.TryGetCadObject(polyline.Vertices.Seqend.Handle, out Seqend inner));
		Assert.NotNull(inner);
	}

	[Fact]
	public void OnSeqendRemovedTest()
	{
		CadDocument doc = new CadDocument();

		Polyline2D polyline = new Polyline2D();
		polyline.Vertices.Add(new Vertex2D());
		Seqend holder = polyline.Vertices.Seqend;

		doc.Entities.Add(polyline);

		polyline.Vertices.Clear();

		Assert.True(holder.Handle == 0);
		Assert.False(doc.TryGetCadObject(holder.Handle, out Seqend inner));
		Assert.Null(inner);
	}

	[Fact]
	public void ReadDxfRegistersPolylineSeqend()
	{
		CadDocument document = new CadDocument(ACadVersion.AC1032);
		Polyline2D polyline = new Polyline2D(new[] { new Vertex2D(XYZ.Zero), new Vertex2D(XYZ.AxisX) }, false);
		document.Entities.Add(polyline);
		ulong handle = polyline.Vertices.Seqend.Handle;

		using MemoryStream output = new MemoryStream();
		DxfWriter.Write(output, document);

		using MemoryStream input = new MemoryStream(output.ToArray());
		CadDocument written = DxfReader.Read(input);
		Polyline2D reopened = Assert.Single(written.Entities.OfType<Polyline2D>());
		Seqend seqend = reopened.Vertices.Seqend;

		Assert.Equal(handle, seqend.Handle);
		Assert.Same(reopened, seqend.Owner);
		Assert.Same(written, seqend.Document);
		Assert.Same(seqend, written.GetCadObject<Seqend>(handle));

		reopened.Vertices.Clear();
		Assert.Null(written.GetCadObject<Seqend>(handle));
	}

	[Fact]
	public void RemoveOneOfManyKeepsSeqendTest()
	{
		CadDocument doc = new CadDocument();

		Polyline2D polyline = new Polyline2D();
		Vertex2D first = new Vertex2D();
		polyline.Vertices.Add(first);
		polyline.Vertices.Add(new Vertex2D());

		doc.Entities.Add(polyline);
		ulong handle = polyline.Vertices.Seqend.Handle;

		Assert.True(polyline.Vertices.Remove(first));

		Assert.NotEmpty(polyline.Vertices);
		Assert.Equal(handle, polyline.Vertices.Seqend.Handle);
		Assert.True(doc.TryGetCadObject(handle, out Seqend inner));
		Assert.NotNull(inner);
	}

	[Fact]
	public void RemoveLastUnregistersSeqendTest()
	{
		CadDocument doc = new CadDocument();

		Polyline2D polyline = new Polyline2D();
		Vertex2D vertex = new Vertex2D();
		polyline.Vertices.Add(vertex);
		Seqend holder = polyline.Vertices.Seqend;

		doc.Entities.Add(polyline);

		Assert.True(polyline.Vertices.Remove(vertex));

		Assert.Null(polyline.Vertices.Seqend);
		Assert.True(holder.Handle == 0);
	}

	[Fact]
	public void RemoveMissingItemReturnsFalseTest()
	{
		Polyline2D polyline = new Polyline2D();
		polyline.Vertices.Add(new Vertex2D());

		Assert.False(polyline.Vertices.Remove(new Vertex2D()));
		Assert.NotNull(polyline.Vertices.Seqend);
	}
}
