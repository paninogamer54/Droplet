# Un programmino finto su cui provare le gocce (testo selezionato, finestra Apri, impostazioni)
param($out)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()
$f=New-Object Windows.Forms.Form; $f.Text='Studio di prova'; $f.StartPosition='Manual'; $f.Location='120,110'; $f.Size='900,520'; $f.Font=New-Object Drawing.Font('Segoe UI',11); $f.BackColor='White'; $f.TopMost=$true
$t=New-Object Windows.Forms.TextBox; $t.Location='40,90'; $t.Width=560; $t.Font=New-Object Drawing.Font('Segoe UI',13); $t.Text='ciao marco domani nn riesco a venire, facciamo giovedi?'; $t.AccessibleName='Messaggio'; $f.Controls.Add($t)
$b=New-Object Windows.Forms.Button; $b.Text='Scegli un file'; $b.Location='40,150'; $b.Size='160,38'; $f.Controls.Add($b)
$g=New-Object Windows.Forms.Button; $g.Text='Impostazioni'; $g.Location='700,20'; $g.Size='150,38'; $f.Controls.Add($g)
$n=New-Object Windows.Forms.Button; $n.Text='Nuovo'; $n.Location='40,20'; $n.Size='110,38'; $f.Controls.Add($n)
$e=New-Object Windows.Forms.Button; $e.Text='Esporta'; $e.Location='160,20'; $e.Size='110,38'; $f.Controls.Add($e)
$p=New-Object Windows.Forms.Panel; $p.Location='600,70'; $p.Size='250,190'; $p.BorderStyle='FixedSingle'; $p.Visible=$false; $f.Controls.Add($p); $p.BringToFront()
$y=14; foreach($x in 'Notifiche','Tema scuro','Salva da solo'){ $c=New-Object Windows.Forms.CheckBox; $c.Text=$x; $c.Location="18,$y"; $c.Width=200; $c.Height=34; if($x -eq 'Tema scuro'){ $c.Add_CheckedChanged({ $f.BackColor= if($this.Checked){'#26282E'}else{'White'} }) }; $p.Controls.Add($c); $y+=50 }
$g.Add_Click({ $p.Visible=-not $p.Visible })
$b.Add_Click({ $d=New-Object Windows.Forms.OpenFileDialog; $d.InitialDirectory="$out\file"; $d.Filter='Immagini (*.png;*.jpg)|*.png;*.jpg'; if($d.ShowDialog($f) -eq 'OK'){ [IO.File]::WriteAllText("$out\scelto.txt",$d.FileName); $b.Text=[IO.Path]::GetFileName($d.FileName); $b.Width=220 } })
$k=New-Object Windows.Forms.Timer; $k.Interval=100; $k.Add_Tick({ if(Test-Path "$out\chiudi.txt"){ $f.Close() }; if(Test-Path "$out\apri.txt"){ Remove-Item "$out\apri.txt"; $b.PerformClick() }; if(Test-Path "$out\leggi.txt"){ Remove-Item "$out\leggi.txt"; [IO.File]::WriteAllText("$out\testo.txt",$t.Text) } }); $k.Start()
$f.Add_Shown({ $f.Activate(); $t.Focus(); $t.SelectAll(); [IO.File]::WriteAllText("$out\pronta.txt",[string]$f.Handle) })
[void]$f.ShowDialog()
