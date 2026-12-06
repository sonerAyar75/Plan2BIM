using netDxf;
using netDxf.Entities;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Sources.Dxf;

namespace Plan2BIM.Tests.Drawings;

/// <summary>
/// DrawingReader: path checks, the source chosen by the file extension, and reading errors.
/// </summary>
public class DrawingReaderTests
{
    private readonly DrawingReader _reader = DrawingReader.Default;

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Read_EmptyPath_ThrowsArgumentException(string filePath)
    {
        Assert.Throws<ArgumentException>(() => _reader.Read(filePath));
    }

    [Fact]
    public void Read_NonexistentFile_ThrowsFileNotFoundException()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Missing_{Guid.NewGuid():N}.dxf");

        Assert.Throws<FileNotFoundException>(() => _reader.Read(filePath));
    }

    [Fact]
    public void Read_ValidDxfFile_ReadsTheLine()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Test_{Guid.NewGuid():N}.dxf");
        try
        {
            var document = new DxfDocument();
            document.Entities.Add(new Line(new Vector3(0, 0, 0), new Vector3(5000, 0, 0)));
            document.Save(filePath);

            PlanDrawing drawing = _reader.Read(filePath);

            DrawingLine line = Assert.Single(drawing.OfType<DrawingLine>());
            Assert.Equal(5000, line.End.X, 6);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Read_FileNoSourceReads_ThrowsInvalidDataException()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Test_{Guid.NewGuid():N}.pdf");
        File.WriteAllText(filePath, "not a drawing");
        try
        {
            InvalidDataException error = Assert.Throws<InvalidDataException>(() => _reader.Read(filePath));
            Assert.Contains(".dxf", error.Message);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Read_BrokenDxf_ThrowsInvalidDataException()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Test_{Guid.NewGuid():N}.dxf");
        File.WriteAllText(filePath, "0\nSECTION\n2\nENTITIES\n0\nLINE\n10\nnot a number\n");
        try
        {
            Assert.Throws<InvalidDataException>(() => _reader.Read(filePath));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void SourceFor_ChoosesBySourceExtension_IgnoringCase()
    {
        Assert.Equal("DWG", _reader.SourceFor("plan.DWG")?.Format);
        Assert.Equal("DXF", _reader.SourceFor("plan.dxf")?.Format);
        Assert.Null(_reader.SourceFor("plan.pdf"));
    }

    [Fact]
    public void Reader_WithOnlyTheDxfSource_DoesNotReadDwg()
    {
        var reader = new DrawingReader(new DxfDrawingSource());

        Assert.Null(reader.SourceFor("plan.dwg"));
        Assert.Equal(new[] { ".dxf" }, reader.Extensions);
    }
}
