using ACadSharp.IO;
using System.IO;
namespace ACadSharp.Tests.IO.DWG;
internal static class DwgRoundtrip
{
	internal static CadDocument Roundtrip(CadDocument document, NotificationEventHandler notification = null, DwgWriterConfiguration configuration = null)
	{
		using var output = new MemoryStream();
		using (var writer = new DwgWriter(output, document))
		{
			if (configuration != null) writer.Configuration = configuration;
			writer.Configuration.CloseStream = false;
			writer.OnNotification += notification;
			writer.Write();
		}
		using var input = new MemoryStream(output.ToArray());
		using var reader = new DwgReader(input);
		reader.Configuration.Failsafe = false;
		return reader.Read();
	}
}
