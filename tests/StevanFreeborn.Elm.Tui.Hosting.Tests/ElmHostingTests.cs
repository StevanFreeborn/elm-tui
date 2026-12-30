using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Spectre.Console.Rendering;

using StevanFreeborn.Elm.Tui.Spectre;

namespace StevanFreeborn.Elm.Tui.Hosting.Tests;

public sealed class ElmHostingTests
{
  [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by DI container.")]
  private sealed class CustomTerminalInput : ITerminalInput
  {
    public bool KeyAvailable => false;

    public ConsoleKeyInfo ReadKey(bool intercept)
    {
      return default;
    }

    public TerminalSize GetSize()
    {
      return new(80, 24);
    }
  }

  private sealed class RecordingRenderer : IRenderer<string>
  {
    public List<string> Frames { get; } = [];

    public Task RunAsync(
      Func<Func<string, ValueTask>, CancellationToken, Task> appLoop,
      CancellationToken cancellationToken
    )
    {
      return appLoop(
        view =>
        {
          Frames.Add(view);
          return ValueTask.CompletedTask;
        },
        cancellationToken
      );
    }
  }

  [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by DI container.")]
  private sealed class CustomRenderableRenderer : IRenderer<IRenderable>
  {
    public Task RunAsync(
      Func<Func<IRenderable, ValueTask>, CancellationToken, Task> appLoop,
      CancellationToken cancellationToken
    )
    {
      return Task.CompletedTask;
    }
  }

  [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by DI container.")]
  private sealed class TestProgram : IElmProgram<int, string, string>
  {
    public (int Model, Cmd<string> Cmd) Init()
    {
      return (0, Cmd.OfMsg("increment"));
    }

    public (int Model, Cmd<string> Cmd) Update(int model, string msg)
    {
      return msg == "increment"
        ? (model + 1, Cmd.Quit<string>())
        : (model, Cmd.None<string>());
    }

    public string View(int model)
    {
      return $"count={model}";
    }
  }

  [Fact]
  public void AddElmTui_RegistersDefaultsAndHostedService()
  {
    var builder = Host.CreateApplicationBuilder();
    builder.Services.AddSingleton<IRenderer<string>, RecordingRenderer>();
    builder.Services.AddElmTui<TestProgram, int, string, string>();

    using var host = builder.Build();

    host.Services.GetService<ITerminalInput>().Should().BeOfType<ConsoleTerminalInput>();
    host.Services.GetService<IElmProgram<int, string, string>>().Should().BeOfType<TestProgram>();
    host.Services.GetServices<IHostedService>()
      .Should().ContainSingle(s => s is ElmHostedService<int, string, string>);
  }

  [Fact]
  public void AddElmTui_RespectsPreRegisteredTerminalInput()
  {
    var services = new ServiceCollection();
    services.AddSingleton<ITerminalInput, CustomTerminalInput>();
    services.AddSingleton<IRenderer<string>, RecordingRenderer>();
    services.AddElmTui<TestProgram, int, string, string>();

    using var provider = services.BuildServiceProvider();

    provider.GetService<ITerminalInput>().Should().BeOfType<CustomTerminalInput>();
  }

  [Fact]
  public void AddSpectreRenderer_RegistersRendererAndRespectsExisting()
  {
    var defaultServices = new ServiceCollection();
    defaultServices.AddSpectreRenderer(useAlternateScreen: false);
    using var defaultProvider = defaultServices.BuildServiceProvider();
    defaultProvider.GetService<IRenderer<IRenderable>>().Should().BeOfType<SpectreLiveRenderer>();

    var customServices = new ServiceCollection();
    customServices.AddSingleton<IRenderer<IRenderable>, CustomRenderableRenderer>();
    customServices.AddSpectreRenderer();
    using var customProvider = customServices.BuildServiceProvider();
    customProvider.GetService<IRenderer<IRenderable>>().Should().BeOfType<CustomRenderableRenderer>();
  }

  [Fact]
  public async Task HostRunAsync_ExecutesProgramAndStopsHostOnQuit()
  {
    var renderer = new RecordingRenderer();
    var builder = Host.CreateApplicationBuilder();
    builder.Services.AddSingleton<IRenderer<string>>(renderer);
    builder.Services.AddElmTui<TestProgram, int, string, string>();

    using var host = builder.Build();
    await host.RunAsync(TestContext.Current.CancellationToken);

    renderer.Frames.Should().Equal("count=0", "count=1");
  }
}