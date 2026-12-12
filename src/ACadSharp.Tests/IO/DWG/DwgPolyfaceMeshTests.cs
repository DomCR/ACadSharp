using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgPolyfaceMeshTests
{
	[Theory]
	[InlineData(ACadVersion.AC1014)]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void PolyfaceMeshKeepsVerticesAndFaces(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		PolyfaceMesh mesh = new PolyfaceMesh();
		mesh.Vertices.Add(new VertexFaceMesh(new XYZ(0, 0, 0)));
		mesh.Vertices.Add(new VertexFaceMesh(new XYZ(1, 0, 0)));
		mesh.Vertices.Add(new VertexFaceMesh(new XYZ(1, 1, 0)));
		mesh.Vertices.Add(new VertexFaceMesh(new XYZ(0, 1, 0)));
		mesh.Faces.Add(new VertexFaceRecord { Index1 = 1, Index2 = 2, Index3 = 3, Index4 = 4 });
		doc.Entities.Add(mesh);
		//An entity after the mesh, to see that the entity chain goes on
		doc.Entities.Add(new Line(XYZ.Zero, new XYZ(5, 5, 0)));

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadDocument read = DwgReader.Read(new MemoryStream(stream.ToArray()));

		PolyfaceMesh result = read.Entities.OfType<PolyfaceMesh>().Single();
		Assert.Equal(new[] { new XYZ(0, 0, 0), new XYZ(1, 0, 0), new XYZ(1, 1, 0), new XYZ(0, 1, 0) },
			result.Vertices.Select(v => v.Location).ToArray());
		VertexFaceRecord face = Assert.Single(result.Faces);
		Assert.Equal(new short[] { 1, 2, 3, 4 }, new[] { face.Index1, face.Index2, face.Index3, face.Index4 });
		Assert.Single(read.Entities.OfType<Line>());
	}
}
