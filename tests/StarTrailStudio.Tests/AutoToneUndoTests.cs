using System.Text.Json;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestAutoToneUndo(string directory)
    {
        var model = UndoModel(directory);
        model.Develop.Contrast = 12;
        model.Develop.Highlights = -15;
        model.Develop.Shadows = 8;
        model.Develop.Blacks = -5;
        model.DevelopChanged();
        model.ResetUndoHistory();
        string before = JsonSerializer.Serialize(model.Develop);
        var source = new StarTrailStudio.Imaging.LinearImage(2, 1);
        Array.Fill(source.Data, .12f);
        var pixelsBefore = BasicDevelop.Apply(source, model.Develop).Data;
        PumpSelectionTask(model.AutoDevelopAsync(false));
        Assert(JsonSerializer.Serialize(model.Develop) != before, "Automatic tone did not change development.");
        model.UndoCommand.Execute(null);
        Assert(JsonSerializer.Serialize(model.Develop) == before, "Undo must restore all automatic tone controls together.");
        Assert(BasicDevelop.Apply(source, model.Develop).Data.SequenceEqual(pixelsBefore), "Automatic tone undo must restore exact developed pixels.");
        Assert(!model.UndoCommand.CanExecute(null), "Automatic tone must form exactly one undo operation.");
    }
}
