Option Explicit
Dim shell, folder, quote
Set shell = CreateObject("WScript.Shell")
folder = CreateObject("Scripting.FileSystemObject").GetParentFolderName(WScript.ScriptFullName)
quote = Chr(34)
shell.Run "mshta.exe " & quote & folder & "\CatClick.hta" & quote, 1, False
