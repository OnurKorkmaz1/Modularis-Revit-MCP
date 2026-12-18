using Modularis.Revit.Mcp.Contracts;
using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Modularis.Revit.Mcp.Execution;

public sealed class McpApprovalStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<string, PendingApproval> _pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ApprovedOperation> _approved = new(StringComparer.Ordinal);

    public string Request(BridgeRequest request)
    {
        PurgeExpired();
        var id = Guid.NewGuid().ToString("N");
        _pending[id] = new PendingApproval(Fingerprint(request), DateTime.UtcNow + Lifetime);
        return id;
    }

    // Intended for the trusted Revit UI approval surface, never for an MCP client call.
    public string Approve(string approvalId)
    {
        PurgeExpired();
        if (!_pending.TryRemove(approvalId, out var pending) || pending.ExpiresUtc <= DateTime.UtcNow)
            return string.Empty;

        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        _approved[token] = new ApprovedOperation(pending.Fingerprint, DateTime.UtcNow + Lifetime);
        return token;
    }

    public bool Consume(string token, BridgeRequest request)
    {
        PurgeExpired();
        if (string.IsNullOrWhiteSpace(token) || !_approved.TryRemove(token, out var approved)) return false;
        return approved.ExpiresUtc > DateTime.UtcNow && string.Equals(approved.Fingerprint, Fingerprint(request), StringComparison.Ordinal);
    }

    private static string Fingerprint(BridgeRequest request)
    {
        var value = $"{request.SessionToken}\n{request.ToolId}\n{request.ArgumentsJson}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private void PurgeExpired()
    {
        var now = DateTime.UtcNow;
        foreach (var item in _pending) if (item.Value.ExpiresUtc <= now) _pending.TryRemove(item.Key, out _);
        foreach (var item in _approved) if (item.Value.ExpiresUtc <= now) _approved.TryRemove(item.Key, out _);
    }

    private sealed record PendingApproval(string Fingerprint, DateTime ExpiresUtc);
    private sealed record ApprovedOperation(string Fingerprint, DateTime ExpiresUtc);
}
