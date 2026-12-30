using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace StevanFreeborn.Elm.Tui.Hosting;

/// <summary>
/// Extension methods for registering an <see cref="IElmProgram{TModel, TMsg, TView}"/> with dependency injection.
/// </summary>
public static class ElmTuiServiceCollectionExtensions
{
  /// <summary>
  /// Registers an Elm TUI program, a default <see cref="ConsoleTerminalInput"/> (if none is registered),
  /// and the <see cref="ElmHostedService{TModel, TMsg, TView}"/> background service.
  /// </summary>
  /// <typeparam name="TProgram">The program implementation type.</typeparam>
  /// <typeparam name="TModel">The immutable application state type.</typeparam>
  /// <typeparam name="TMsg">The message type.</typeparam>
  /// <typeparam name="TView">The view representation produced for the renderer.</typeparam>
  /// <param name="services">The service collection.</param>
  /// <returns>The same service collection for chaining.</returns>
  public static IServiceCollection AddElmTui<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProgram,
    TModel,
    TMsg,
    TView>(this IServiceCollection services)
    where TProgram : class, IElmProgram<TModel, TMsg, TView>
  {
    ArgumentNullException.ThrowIfNull(services);

    services.TryAddSingleton<ITerminalInput, ConsoleTerminalInput>();
    services.AddSingleton<IElmProgram<TModel, TMsg, TView>, TProgram>();
    services.AddHostedService<ElmHostedService<TModel, TMsg, TView>>();

    return services;
  }
}