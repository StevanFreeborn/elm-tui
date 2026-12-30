using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Spectre.Console.Rendering;

namespace StevanFreeborn.Elm.Tui.Spectre;

/// <summary>
/// Extension methods for registering <see cref="SpectreLiveRenderer"/> with dependency injection.
/// </summary>
public static class SpectreServiceCollectionExtensions
{
  /// <summary>
  /// Registers <see cref="SpectreLiveRenderer"/> as the <see cref="IRenderer{TView}"/> for <see cref="IRenderable"/>
  /// views if no renderer is already registered.
  /// </summary>
  /// <param name="services">The service collection.</param>
  /// <param name="useAlternateScreen">Whether to enter and exit the terminal alternate screen buffer.</param>
  /// <returns>The same service collection for chaining.</returns>
  public static IServiceCollection AddSpectreRenderer(
    this IServiceCollection services,
    bool useAlternateScreen = true
  )
  {
    ArgumentNullException.ThrowIfNull(services);

    services.TryAddSingleton<IRenderer<IRenderable>>(_ =>
      new SpectreLiveRenderer(useAlternateScreen: useAlternateScreen));

    return services;
  }
}