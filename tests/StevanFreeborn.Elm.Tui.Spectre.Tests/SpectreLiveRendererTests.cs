using AwesomeAssertions;

using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;

namespace StevanFreeborn.Elm.Tui.Spectre.Tests;

public sealed class SpectreLiveRendererTests
{
  private sealed record SimpleModel(string Text);
  private sealed record SetText(string Text);

  private sealed class SimpleProgram : IElmProgram<SimpleModel, SetText, IRenderable>
  {
    public (SimpleModel Model, Cmd<SetText> Cmd) Init() =>
      (new SimpleModel("initial"), Cmd.OfMsg(new SetText("updated")));

    public (SimpleModel Model, Cmd<SetText> Cmd) Update(SimpleModel model, SetText msg) =>
      (model with { Text = msg.Text }, Cmd.Quit<SetText>());

    public IRenderable View(SimpleModel model) => new Text(model.Text);
  }

  [Fact]
  public async Task RunAsync_RendersUpdatedViewsToAnsiConsole()
  {
    using var console = new TestConsole();
    var renderer = new SpectreLiveRenderer(console, useAlternateScreen: false);
    var program = new SimpleProgram();

    await ElmRuntime.RunAsync(program, renderer, CancellationToken.None);

    console.Output.Should().Contain("updated");
  }
}
