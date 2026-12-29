namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Defines an Elm Architecture program.
/// </summary>
/// <typeparam name="TModel">The immutable application state type.</typeparam>
/// <typeparam name="TMsg">The message type.</typeparam>
/// <typeparam name="TView">The view representation produced for the renderer.</typeparam>
public interface IElmProgram<TModel, TMsg, out TView>
{
  /// <summary>
  /// Produces the initial model and any startup command.
  /// </summary>
  (TModel Model, Cmd<TMsg> Cmd) Init();

  /// <summary>
  /// Purely transitions the model in response to a message, optionally returning a command.
  /// </summary>
  (TModel Model, Cmd<TMsg> Cmd) Update(TModel model, TMsg msg);

  /// <summary>
  /// Projects the current model into a view representation.
  /// </summary>
  TView View(TModel model);

  /// <summary>
  /// Declares the active subscriptions for the current model.
  /// </summary>
  Sub<TMsg> Subscriptions(TModel model) => Sub.None<TMsg>();
}