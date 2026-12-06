using Plan2BIM.Core.Drawings;
using Plan2BIM.Sources.Dwg;
using Plan2BIM.Sources.Dxf;

namespace Plan2BIM.App;

/// <summary>Entry point of the Plan2BIM desktop application.</summary>
static class Program
{
    /// <summary>Starts the WinForms application with <see cref="MainForm"/>, reading DXF and DWG files.</summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        DrawingReader.Default = new DrawingReader(new DxfDrawingSource(), new DwgDrawingSource());
        Application.Run(new MainForm());
    }
}
