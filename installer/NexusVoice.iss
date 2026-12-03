[Setup]
AppId=NexusVoiceAssistant
AppName=Nexus Voice Assistant
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\NexusVoice
DefaultGroupName=Nexus Voice Assistant
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=NexusVoiceSetup
CloseApplications=yes
RestartApplications=no
SetupMutex=NexusVoiceInstallation
Compression=lzma2
SolidCompression=yes

[Files]
Source: "..\assistant\bin\Release\net48\NexusVoice.exe"; DestDir: "{app}"; Flags: ignoreversion
#ifdef SignedUpdates
Source: "..\dist\release-public.xml"; DestDir: "{app}"; Flags: ignoreversion
#endif

[Icons]
Name: "{userprograms}\Nexus Voice Assistant"; Filename: "{app}\NexusVoice.exe"
Name: "{userstartup}\Nexus Voice Assistant"; Filename: "{app}\NexusVoice.exe"

[Run]
Filename: "{app}\NexusVoice.exe"; Flags: nowait
