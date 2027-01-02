[Setup]
AppId=MaenishDeviceAssistant
AppName=Maenish Local
AppVersion=2.0.0-preview.2
DefaultDirName={localappdata}\Programs\MaenishDevice
PrivilegesRequired=lowest
OutputDir=local-out
OutputBaseFilename=Maenish-2.0.0-preview.2-Setup
UninstallDisplayIcon={app}\Device.exe
[Files]
Source: "Device.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "InTheHand.Net.Bluetooth.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "32feet-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Maenish Local"; Filename: "{app}\Device.exe"
Name: "{userdesktop}\Maenish Local"; Filename: "{app}\Device.exe"
