#!/bin/bash
# Sync FokusZeit-Win sources to the Windows test PC and build there.
set -e
cd "$(dirname "$0")"
FILES="FokusZeit.csproj app.manifest App.xaml App.xaml.cs MainWindow.xaml MainWindow.xaml.cs DialControl.cs AppStore.cs FocusEngine.cs Config.cs TestHarness.cs build.cmd publish.cmd installer/YourFocus.iss installer/mksetup.cmd"
scp -q -i ~/.ssh/win_mato $FILES "mato@192.168.178.81:C:/Users/mato/FokusZeit-Win/"
ssh -i ~/.ssh/win_mato mato@192.168.178.81 "cmd /c C:\Users\mato\FokusZeit-Win\build.cmd"
