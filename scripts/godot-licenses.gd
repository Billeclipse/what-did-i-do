# Writes the licence of the engine and of every part in it, as this very engine build reports them (used by build-release.ps1):
#   godot --headless --path godot --script ../scripts/godot-licenses.gd -- <file>
extends SceneTree

func _init() -> void:
	var file := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	file.store_line("Godot Engine %s (https://godotengine.org)\n" % Engine.get_version_info().string)
	file.store_line(Engine.get_license_text())
	file.store_line("\n==== Parts of the engine ====")
	for part in Engine.get_copyright_info():
		file.store_line("\n%s" % part.name)
		for piece in part.parts:
			for line in piece.copyright:
				file.store_line("  (c) %s" % line)
			file.store_line("  Licence: %s" % piece.license)
	var licences := Engine.get_license_info()
	for name in licences:
		file.store_line("\n==== %s ====\n\n%s" % [name, licences[name]])
	file.close()
	quit()
