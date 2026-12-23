[Setup]
AppId={{8F3B9A21-4E5C-4D7A-9B12-6C8E1A2F3D40}
AppName=Supermercado ERP
AppVersion=1.0.0
AppPublisher=SupermercadoERP
DefaultDirName={autopf}\SupermercadoERP
DefaultGroupName=Supermercado ERP
UninstallDisplayIcon={app}\SupermercadoERP.Desktop.exe
OutputDir=..\publish\installer
OutputBaseFilename=SupermercadoERP-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el &Escritorio"; GroupDescription: "Accesos directos:"; Flags: checkedonce

[Files]
Source: "..\publish\desktop-win-x64\SupermercadoERP.Desktop.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\desktop-win-x64\*"; Excludes: "CrearAccesoDirecto.bat,*.pdb"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\publish\api-win-x64\*"; Excludes: "*.pdb"; DestDir: "{app}\api"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "pgsql\*"; DestDir: "{app}\pgsql"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "schema.sql"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Supermercado ERP"; Filename: "{app}\SupermercadoERP.Desktop.exe"
Name: "{group}\Desinstalar Supermercado ERP"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Supermercado ERP"; Filename: "{app}\SupermercadoERP.Desktop.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SupermercadoERP.Desktop.exe"; Description: "Ejecutar Supermercado ERP ahora"; Flags: nowait postinstall skipifsilent

[Code]
var
  TerminalPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  TerminalPage := CreateInputQueryPage(
    wpSelectTasks,
    'Configuración de Terminal',
    'Identificación de esta PC de mostrador',
    'Completá los datos de esta caja y la dirección del servidor API. Se guardarán automáticamente en terminal.json.'
  );

  TerminalPage.Add('Sucursal ID:', False);
  TerminalPage.Add('Número de Caja (1, 2, 3...):', False);
  TerminalPage.Add('Nombre visible (ej. Caja 1):', False);
  TerminalPage.Add('URL del Servidor API:', False);

  TerminalPage.Values[0] := '1';
  TerminalPage.Values[1] := '1';
  TerminalPage.Values[2] := 'Caja 1';
  TerminalPage.Values[3] := 'http://localhost:5254';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  SucursalId, NumeroCaja: Integer;
  ApiUrl: String;
begin
  Result := True;

  if CurPageID = TerminalPage.ID then
  begin
    SucursalId := StrToIntDef(Trim(TerminalPage.Values[0]), 0);
    NumeroCaja := StrToIntDef(Trim(TerminalPage.Values[1]), 0);
    ApiUrl := Trim(TerminalPage.Values[3]);

    if SucursalId <= 0 then
    begin
      MsgBox('Ingresá un Sucursal ID válido (número entero mayor a 0).', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    if NumeroCaja <= 0 then
    begin
      MsgBox('Ingresá un Número de Caja válido (número entero mayor a 0).', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    if ApiUrl = '' then
    begin
      MsgBox('Ingresá la URL del Servidor API (ej. http://192.168.1.50:5254).', mbError, MB_OK);
      Result := False;
      Exit;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ConfigDir, ConfigFile, JsonContent: String;
  SucursalId, NumeroCaja: Integer;
  Nombre, ApiUrl: String;
begin
  if CurStep = ssPostInstall then
  begin
    SucursalId := StrToIntDef(Trim(TerminalPage.Values[0]), 1);
    NumeroCaja := StrToIntDef(Trim(TerminalPage.Values[1]), 1);
    Nombre := Trim(TerminalPage.Values[2]);
    if Nombre = '' then
      Nombre := 'Caja ' + IntToStr(NumeroCaja);

    ApiUrl := Trim(TerminalPage.Values[3]);
    while (Length(ApiUrl) > 1) and (ApiUrl[Length(ApiUrl)] = '/') do
      Delete(ApiUrl, Length(ApiUrl), 1);

    StringChangeEx(Nombre, '"', '\"', True);
    StringChangeEx(ApiUrl, '"', '\"', True);

    ConfigDir := ExpandConstant('{userappdata}\SupermercadoERP');
    ForceDirectories(ConfigDir);
    ConfigFile := ConfigDir + '\terminal.json';

    JsonContent :=
      '{' + #13#10 +
      '  "SucursalId": ' + IntToStr(SucursalId) + ',' + #13#10 +
      '  "NumeroCaja": ' + IntToStr(NumeroCaja) + ',' + #13#10 +
      '  "Nombre": "' + Nombre + '",' + #13#10 +
      '  "ApiUrl": "' + ApiUrl + '"' + #13#10 +
      '}' + #13#10;

    SaveStringToFile(ConfigFile, JsonContent, False);
  end;
end;
