| Comando | Flag Win32 | Valor Hex | Efeito (`on` / `off`) |
| :--- | :--- | :--- | :--- |
| `modeflag select on` | `ENABLE_QUICK_EDIT_MODE` | `0x0040` | Ativa a seleção de texto com o rato na consola. |
| `modeflag select off` | `ENABLE_QUICK_EDIT_MODE` | `0x0040` | Desativa a seleção com o rato (evita pausar a consola ao clicar). |
| `modeflag mouse on` | `ENABLE_MOUSE_INPUT` | `0x0010` | Ativa o envio de eventos do rato para `ReadConsoleInput`. |
| `modeflag mouse off` | `ENABLE_MOUSE_INPUT` | `0x0010` | Desativa a captura de eventos do rato pela consola. |
| `modeflag echo on` | `ENABLE_ECHO_INPUT` | `0x0004` | Mostra no ecrã os caracteres digitados no teclado. |
| `modeflag echo off` | `ENABLE_ECHO_INPUT` | `0x0004` | Oculta os caracteres digitados no ecrã (modo "às cegas"). |
| `modeflag proc on` | `ENABLE_PROCESSED_INPUT` | `0x0001` | Faz o Windows processar teclas de controlo (como `Ctrl+C`). |
| `modeflag proc off` | `ENABLE_PROCESSED_INPUT` | `0x0001` | Envia `Ctrl+C` e teclas de controlo como eventos brutos ao programa. |
| `modeflag vt on` | `ENABLE_VIRTUAL_TERMINAL_INPUT` | `0x0200` | Ativa sequências de escape ANSI/Virtual Terminal na entrada. |
| `modeflag vt off` | `ENABLE_VIRTUAL_TERMINAL_INPUT` | `0x0200` | Desativa sequências de escape ANSI/Virtual Terminal na entrada. |