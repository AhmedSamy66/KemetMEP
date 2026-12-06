Put the ribbon icons here (PNG, 32x32 recommended). Every *.png in this folder is embedded into MEPPanel.dll
at build time - no other setting is needed.

File names the ribbon looks for (see ButtonCatalog.cs):
  add.png
  adjust.png
  bleacher.png
  broom.png
  cable.png
  chat.png
  click.png
  dataTable.png
  diagram.png
  draw.png
  drill.png
  elevation.png
  export.png
  fingerprint.png
  iconCsharp.png
  move.png
  multi.png
  scale.png
  search1.png
  search2.png
  search3.png
  sheets.png
  socket.png
  sprinkler.png
  swap.png
  tag.png
  transfer.png
  weight.png

If a file is missing the button still works - it just shows a coloured tile with the first letter of its caption,
and the log (%LOCALAPPDATA%\MEPPanel\MEPPanel.log) says which icon was not found.
