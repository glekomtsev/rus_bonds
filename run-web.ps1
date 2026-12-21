$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$web = Join-Path $root "web"
if (-not (Test-Path (Join-Path $web "index.html"))) {
  throw "web/index.html not found"
}

$port = 8787
$portsToTry = @(8787, 8788, 8789, 8790, 8791)
$prefix = "http://127.0.0.1:$port/"

function Start-Listener([string]$pfx) {
  $l = New-Object System.Net.HttpListener
  $l.Prefixes.Add($pfx)
  $l.Start()
  return $l
}

$listener = $null
$url = $null
foreach ($p in $portsToTry) {
  foreach ($hostName in @('127.0.0.1', 'localhost')) {
    $pfxTry = "http://$hostName`:$p/"
    try {
      $listener = Start-Listener $pfxTry
      $url = $pfxTry
      $port = $p
      break
    } catch {
      $listener = $null
    }
  }
  if ($null -ne $listener) { break }
}
if ($null -eq $listener) { throw "Could not start HTTP listener. Ports tried: $($portsToTry -join ', ')" }

$refreshIntervalSec = 60
Write-Host "Starting MOS Bond Screener (web) at $url"
Write-Host "Live updates: WebSocket at $($url.Replace('http','ws'))ws (push every $refreshIntervalSec sec)"
Write-Host "Press Ctrl+C to stop."

try { Start-Process $url | Out-Null } catch { }

$mime = @{
  ".html" = "text/html; charset=utf-8"
  ".css"  = "text/css; charset=utf-8"
  ".js"   = "application/javascript; charset=utf-8"
  ".json" = "application/json; charset=utf-8"
  ".svg"  = "image/svg+xml"
  ".png"  = "image/png"
  ".ico"  = "image/x-icon"
}

$fullWeb = [System.IO.Path]::GetFullPath($web)
$wsClients = [System.Collections.ArrayList]::Synchronized((New-Object System.Collections.ArrayList))
$lastBroadcast = [DateTime]::UtcNow

function Send-WsText($ws, [string]$text) {
  if ($null -eq $ws -or $ws.State -ne [System.Net.WebSockets.WebSocketState]::Open) { return $false }
  $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
  $seg = New-Object System.ArraySegment[byte] (, $bytes)
  $ws.SendAsync($seg, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, [Threading.CancellationToken]::None).Wait()
  return $true
}

function Broadcast-Refresh() {
  $msg = '{"type":"refresh","section":"all","ts":' + [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() + '}'
  $dead = @()
  foreach ($client in @($wsClients)) {
    try {
      if (-not (Send-WsText $client.WebSocket $msg)) { $dead += $client }
    } catch { $dead += $client }
  }
  foreach ($d in $dead) {
    try { $wsClients.Remove($d) } catch { }
    try { $d.WebSocket.Dispose() } catch { }
  }
}

function Handle-WebSocket($context) {
  try {
    $wsContext = $context.AcceptWebSocketAsync($null).GetAwaiter().GetResult()
    $ws = $wsContext.WebSocket
    $client = [pscustomobject]@{ WebSocket = $ws }
    [void]$wsClients.Add($client)
    # Send hello (no immediate refresh to avoid double-load on page open)
    try { Send-WsText $ws '{"type":"hello","refresh":false}' } catch { }
    # Keep connection alive by draining incoming messages until closed
    $buffer = New-Object byte[] 1024
    $seg = New-Object System.ArraySegment[byte] (, $buffer)
    while ($ws.State -eq [System.Net.WebSockets.WebSocketState]::Open) {
      $result = $ws.ReceiveAsync($seg, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
      if ($result.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) {
        try { $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "bye", [Threading.CancellationToken]::None).Wait() } catch { }
        break
      }
      # ignore client messages (pings/text) but keep socket alive
    }
  } catch {
    # ignore
  } finally {
    # remove dead entries
    $dead = @()
    foreach ($client in @($wsClients)) {
      try { if ($client.WebSocket.State -ne [System.Net.WebSockets.WebSocketState]::Open) { $dead += $client } } catch { $dead += $client }
    }
    foreach ($d in $dead) { try { $wsClients.Remove($d) } catch { }; try { $d.WebSocket.Dispose() } catch { } }
  }
}

function Serve-Static($context) {
  try {
    $path = $context.Request.Url.AbsolutePath.TrimStart('/')
    if ([string]::IsNullOrWhiteSpace($path)) { $path = "index.html" }
    $path = $path -replace '/', '\'
    $file = Join-Path $web $path
    $fullFile = [System.IO.Path]::GetFullPath($file)

    if (-not $fullFile.StartsWith($fullWeb, [System.StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path $fullFile -PathType Leaf)) {
      $bytes = [System.Text.Encoding]::UTF8.GetBytes("Not found")
      $context.Response.StatusCode = 404
      $context.Response.ContentType = "text/plain; charset=utf-8"
      $context.Response.ContentLength64 = $bytes.Length
      $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
      return
    }

    $ext = [System.IO.Path]::GetExtension($fullFile).ToLowerInvariant()
    $contentType = $mime[$ext]
    if (-not $contentType) { $contentType = "application/octet-stream" }
    $bytes = [System.IO.File]::ReadAllBytes($fullFile)
    $context.Response.StatusCode = 200
    $context.Response.ContentType = $contentType
    $context.Response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate")
    $context.Response.ContentLength64 = $bytes.Length
    $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
  } finally {
    try { $context.Response.OutputStream.Close() } catch { }
    try { $context.Response.Close() } catch { }
  }
}

try {
  while ($listener.IsListening) {
    $async = $listener.BeginGetContext($null, $null)
    # Wait with timeout so we can run periodic broadcast
    $waited = 0
    while (-not $async.AsyncWaitHandle.WaitOne(1000)) {
      $waited += 1
      $elapsed = ([DateTime]::UtcNow - $lastBroadcast).TotalSeconds
      if ($elapsed -ge $refreshIntervalSec) {
        Broadcast-Refresh
        $lastBroadcast = [DateTime]::UtcNow
      }
      if (-not $listener.IsListening) { break }
    }
    if (-not $listener.IsListening) { break }
    $context = $null
    try { $context = $listener.EndGetContext($async) } catch { continue }

    # periodic broadcast check (also when requests arrive)
    $elapsed = ([DateTime]::UtcNow - $lastBroadcast).TotalSeconds
    if ($elapsed -ge $refreshIntervalSec) {
      Broadcast-Refresh
      $lastBroadcast = [DateTime]::UtcNow
    }

    if ($context.Request.IsWebSocketRequest -and $context.Request.Url.AbsolutePath -eq '/ws') {
      # Handle websocket in a background runspace to avoid blocking HTTP
      $rs = [runspacefactory]::CreateRunspace()
      $rs.ApartmentState = "MTA"
      $rs.Open()
      $rs.SessionStateProxy.SetVariable('ctx', $context)
      $rs.SessionStateProxy.SetVariable('wsClients', $wsClients)
      $ps = [powershell]::Create()
      $ps.Runspace = $rs
      [void]$ps.AddScript({
        param($ctx, $clients)
        function Send-WsText($ws, [string]$text) {
          if ($null -eq $ws -or $ws.State -ne [System.Net.WebSockets.WebSocketState]::Open) { return $false }
          $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
          $seg = New-Object System.ArraySegment[byte] (, $bytes)
          $ws.SendAsync($seg, [System.Net.WebSockets.WebSocketMessageType]::Text, $true, [Threading.CancellationToken]::None).Wait()
          return $true
        }
        try {
          $wsContext = $ctx.AcceptWebSocketAsync($null).GetAwaiter().GetResult()
          $ws = $wsContext.WebSocket
          $client = [pscustomobject]@{ WebSocket = $ws }
          [void]$clients.Add($client)
          try { Send-WsText $ws '{"type":"hello","refresh":false}' } catch { }
          $buffer = New-Object byte[] 1024
          $seg = New-Object System.ArraySegment[byte] (, $buffer)
          while ($ws.State -eq [System.Net.WebSockets.WebSocketState]::Open) {
            $result = $ws.ReceiveAsync($seg, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
            if ($result.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) {
              try { $ws.CloseAsync([System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure, "bye", [Threading.CancellationToken]::None).Wait() } catch { }
              break
            }
          }
        } catch { }
        finally {
          $dead = @()
          foreach ($c in @($clients)) { try { if ($c.WebSocket.State -ne [System.Net.WebSockets.WebSocketState]::Open) { $dead += $c } } catch { $dead += $c } }
          foreach ($d in $dead) { try { $clients.Remove($d) } catch { }; try { $d.WebSocket.Dispose() } catch { } }
        }
      }).AddArgument($context).AddArgument($wsClients)
      [void]$ps.BeginInvoke()
      continue
    }

    Serve-Static $context
  }
} finally {
  foreach ($client in @($wsClients)) { try { $client.WebSocket.Dispose() } catch { } }
  if ($listener.IsListening) { $listener.Stop() }
  $listener.Close()
}
