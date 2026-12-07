using System.Text;
using DiscUtils.Iso9660;
using EliteLevel.Disc.Core.Extract;
using EliteLevel.Disc.Core.Formats;

namespace EliteLevel.Disc.Core.Tests;

public class VideoPartitionTests
{
    [Fact]
    public async Task Redump_video_partition_is_a_system_folder()
    {
        using var temp = new TempDir();
        var video = new CDBuilder { UseJoliet = true, VolumeIdentifier = "XGD3DVD" };
        video.AddFile("VIDEO_TS/VIDEO_TS.IFO", Encoding.ASCII.GetBytes("ifo"));
        var prefix = new MemoryStream();
        video.Build(prefix);
        var partition = XdvdfsBuilder.BuildPartition([("default.xex", Encoding.ASCII.GetBytes("xex"))]);
        var path = XdvdfsBuilder.WriteImage(temp.Path, "xgd3.iso", partition, 0x02080000L, prefix.ToArray());

        await using (var image = await DiscImages.OpenAsync(path))
        {
            Assert.Equal("XGD3 Redump", image.Identity.Layout);
            Assert.DoesNotContain(image.Root.Children, node => node.Name == "$VideoPartition");
            Assert.Equal(1, image.Identity.FileCount);
        }

        await using (var shown = await DiscImages.OpenAsync(path, new OpenOptions { ShowSystemUpdate = true }))
        {
            var folder = Assert.Single(shown.Root.Children, node => node.Name == "$VideoPartition");
            var ifo = folder.Children.Single(node => node.Name == "VIDEO_TS").Children.Single();
            Assert.Equal("/$VideoPartition/VIDEO_TS/VIDEO_TS.IFO", ifo.FullPath);
            using (var reader = new StreamReader(ifo.OpenRead()))
            {
                Assert.Equal("ifo", await reader.ReadToEndAsync());
            }

            var dest = Path.Combine(temp.Path, "out");
            await new Extractor().ExtractAsync([shown.Root], new DirectoryInfo(dest), new ExtractOptions(), null, CancellationToken.None);
            Assert.Equal("ifo", await File.ReadAllTextAsync(Path.Combine(dest, "$VideoPartition", "VIDEO_TS", "VIDEO_TS.IFO")));
            Assert.Equal("xex", await File.ReadAllTextAsync(Path.Combine(dest, "default.xex")));
        }
    }

    private sealed class TempDir : IDisposable
    {
        public TempDir()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "discfolio-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
