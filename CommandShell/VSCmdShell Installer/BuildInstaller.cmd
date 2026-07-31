@REM Copyright (C) Microsoft Corporation. All rights reserved.

setlocal enabledelayedexpansion

@REM The path to the WiX directory
set WiXPath=%~1

@REM Setup MSI File
set SETUP_MSI="%~dp0VSCmdShellSetup.msi"

@REM WixObj File
set WIX_OBJ="%~dp0VSCmdShellSetup.wixobj"


@REM Delete the previous MSI, if present.
del /F %SETUP_MSI%

@REM Compile the wxs file
"!WixPath!candle.exe" -out %WIX_OBJ% "%~dp0VSCmdShellSetup.wxs"
if "!ERRORLEVEL!"=="0" (
  echo "Candle generated %WIX_OBJ%"
) else (
  echo "Candle returned !ERRORLEVEL!"
  exit /b !ERRORLEVEL!
)

@REM Build the installer
@REM We are using UI library from MSBee project for VSCmdShell as well.
"!WixPath!light.exe" -out %SETUP_MSI% %WIX_OBJ% "!WixPath!wixui.wixlib" "!WixPath!wixca.wixlib" -loc "!WixPath!WixUI_en-us.wxl"

if "!ERRORLEVEL!"=="0" (
  echo "Light generated %SETUP_MSI%"
) else (
  echo "Light returned !ERRORLEVEL!"
  exit /b !ERRORLEVEL!
)

exit /b !ERRORLEVEL!
