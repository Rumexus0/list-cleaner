List Cleaner is a redesigned, lightweight standby memory monitor and cleaner
that mirrors the exact core functionality and workflow of ISLC v1.0.4.5.

Command line flags:
-minimized                                 --> Start minimized to tray and auto-start monitoring
-polling "your value without quote"        --> Set the memory polling rate (ms)
-listsize "your value without quote"       --> Purge standby list when list size >= this value (MB)
-freememory "your value without quote"     --> Purge standby list when free memory <= this value (MB)
-runonce                                   --> Poll once, purge if thresholds match, and exit
-purge                                     --> Purge standby list and exit (works even while running)

"-listsize" and "-freememory" work in pair. If both are not specified, config.json values are used.
"-polling" is ignored when "-runonce" is specified.

Example:
"List Cleaner.exe" -minimized -polling 500 -listsize 1024 -freememory 1024

Rebuild from source:
Run .\build.ps1 in PowerShell (uses built-in .NET Framework 4.x csc.exe).
