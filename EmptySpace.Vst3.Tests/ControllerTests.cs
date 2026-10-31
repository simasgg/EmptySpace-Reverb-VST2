using EmptySpace.Dsp.Parameters;
using EmptySpace.Dsp.Shared;
using EmptySpace.Ui;
using EmptySpace.Vst3.Editor;
using EmptySpace.Vst3.Processing;
using NPlug;

namespace EmptySpace.Vst3.Tests;

/// <summary>
/// The controller as a host sees it: it shows the defaults, a panel gesture reaches the host as one
/// touch (begin, performs, end), a one-off change is a complete edit of its own, a preset picked on
/// the panel is one edit per parameter, values the host set are never sent back, the processor's
/// state becomes the values the host displays, and the editor opens inside a host window.
/// </summary>
public class ControllerTests
{
    private static (EmptySpaceController Controller, RecordingHandler Handler) Open()
    {
        var controller = new EmptySpaceController();
        var handler = new RecordingHandler();
        ((IAudioController)controller).SetControllerHandler(handler);

        return (controller, handler);
    }

    private static int Id(ParamId id) => PluginIdentity.ToVst3Id(id);

    [Fact]
    public void A_Fresh_Controller_Shows_The_Defaults()
    {
        IAudioController controller = new EmptySpaceController();

        foreach (var info in ParameterTable.All)
            Assert.Equal(info.ToNormalized(info.Default), controller.GetParameterNormalized(Id(info.Id)), 6);

        Assert.Equal(0.0, controller.GetParameterNormalized(PluginIdentity.BypassId));
    }

    [Fact]
    public void A_Panel_Gesture_Is_One_Touch()
    {
        var (controller, handler) = Open();
        var parameters = new EditorParameters(controller);
        var id = Id(ParamId.Size);

        parameters.BeginEdit(ParamId.Size);
        parameters.Set(ParamId.Size, 0.6f);
        parameters.Set(ParamId.Size, 0.7f);
        parameters.Set(ParamId.Size, 0.8f);
        parameters.EndEdit(ParamId.Size);

        Assert.Equal([$"begin {id}", $"perform {id}", $"perform {id}", $"perform {id}", $"end {id}"], handler.Calls);
        Assert.Equal(0.8, handler.Performed[^1].Value, 6);
        Assert.Equal(0.8f, parameters.Get(ParamId.Size), 6);
    }

    [Fact]
    public void A_One_Off_Change_Is_A_Complete_Edit()
    {
        var (controller, handler) = Open();
        var parameters = new EditorParameters(controller);
        var id = Id(ParamId.PreDelay);

        parameters.Set(ParamId.PreDelay, 50f);

        Assert.Equal([$"begin {id}", $"perform {id}", $"end {id}"], handler.Calls);
        Assert.Equal(0.25, handler.Performed[0].Value, 6);
        Assert.Equal(50f, parameters.Get(ParamId.PreDelay), 3);
    }

    [Fact]
    public void A_Preset_Picked_On_The_Panel_Is_One_Edit_Per_Parameter()
    {
        var (controller, handler) = Open();
        var parameters = new EditorParameters(controller);
        var strip = new RectangleF(310f, 16f, 330f, 26f);
        var bar = new PresetBarWidget(parameters, strip);

        Assert.True(bar.OnPress(new PointF(strip.Left + 50f, strip.Top + 13f), 1));   // open the list
        Assert.True(bar.OnPress(new PointF(330f, 44f + 4f + 22f + 11f), 1));          // the second row

        var cathedral = ReverbPresets.All[1];
        Assert.Equal(ParameterTable.Count, handler.Calls.Count(call => call.StartsWith("begin ")));
        Assert.Equal(ParameterTable.Count, handler.Calls.Count(call => call.StartsWith("end ")));
        foreach (var info in ParameterTable.All)
            Assert.Equal(cathedral.ValueOf(info.Id), parameters.Get(info.Id), 5);

        Assert.False(bar.Sync());
    }

    [Fact]
    public void Values_The_Host_Set_Are_Not_Sent_Back()
    {
        var (controller, handler) = Open();

        ((IAudioController)controller).SetParameterNormalized(Id(ParamId.Mix), 0.7);

        Assert.Empty(handler.Calls);
        Assert.Equal(0.7f, new EditorParameters(controller).Get(ParamId.Mix), 6);
    }

    [Fact]
    public void The_Processors_State_Becomes_The_Displayed_Values()
    {
        var processor = new EmptySpaceProcessor();
        processor.Model.TableParameters[(int)ParamId.HighCut].NormalizedValue = 0.4;
        processor.Model.TableParameters[(int)ParamId.ModShape].NormalizedValue = 1.0;
        using var state = new MemoryStream();
        ((IAudioProcessor)processor).GetState(state);

        var (controller, handler) = Open();
        state.Position = 0;
        ((IAudioController)controller).SetComponentState(state);

        Assert.Equal(0.4, ((IAudioController)controller).GetParameterNormalized(Id(ParamId.HighCut)), 6);
        Assert.Equal(1.0, ((IAudioController)controller).GetParameterNormalized(Id(ParamId.ModShape)));
        Assert.Empty(handler.Calls);
    }

    [Fact]
    public void The_Editor_Opens_Inside_A_Host_Window()
    {
        Sta.Run(() =>
        {
            var (controller, _) = Open();
            var view = Assert.IsType<EmptySpaceView>(((IAudioController)controller).CreateView());
            using var window = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ClientSize = new Size(view.Size.Right, view.Size.Bottom) };
            window.Show();

            Assert.True(view.IsPlatformTypeSupported(AudioPluginViewPlatform.Hwnd));
            Assert.False(view.CanResize());
            view.Attached(window.Handle, AudioPluginViewPlatform.Hwnd);
            Application.DoEvents();

            Assert.NotNull(view.Control);
            Assert.Equal(new Size(954, 430), view.Control!.Size);
            Assert.True(view.Control.IsHandleCreated);

            view.Removed();
            Assert.Null(view.Control);
        });
    }
}
