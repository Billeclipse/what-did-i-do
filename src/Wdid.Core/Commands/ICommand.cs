using System.Text.Json.Serialization;

namespace Wdid.Core.Commands;

/// <summary>
/// Player intent sent into the simulation ("commands in, events out"). Input devices, scripts and tests all
/// speak this one language, which is what makes runs replayable. The JSON discriminators are the recording format:
/// renaming one breaks old recordings.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(MoveCommand), "move")]
[JsonDerivedType(typeof(RunCommand), "run")]
[JsonDerivedType(typeof(MoveToCommand), "moveTo")]
[JsonDerivedType(typeof(InteractCommand), "interact")]
[JsonDerivedType(typeof(TakeItemCommand), "take")]
[JsonDerivedType(typeof(JumpCommand), "jump")]
[JsonDerivedType(typeof(BendCommand), "bend")]
[JsonDerivedType(typeof(HideCommand), "hide")]
[JsonDerivedType(typeof(MiniGameInputCommand), "miniGame")]
[JsonDerivedType(typeof(DescendCommand), "descend")]
[JsonDerivedType(typeof(ChangeRoleCommand), "changeRole")]
public interface ICommand
{
}
