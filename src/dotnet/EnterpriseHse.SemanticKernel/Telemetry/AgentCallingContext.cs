// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

namespace EnterpriseHse.SemanticKernel.Telemetry;

/// <summary>
/// Ambient execution context establishing the active calling agent's identity for AI telemetry.
/// </summary>
public static class AgentCallingContext
{
    private static readonly AsyncLocal<string?> CurrentAgent = new();

    /// <summary>
    /// Gets the current active agent name, or "DefaultAgent" if not set.
    /// </summary>
    public static string Current => CurrentAgent.Value ?? "DefaultAgent";

    /// <summary>
    /// Begins a scoped execution block attributing all nested LLM calls to the specified agent.
    /// </summary>
    public static IDisposable BeginScope(string agentName)
    {
        var prior = CurrentAgent.Value;
        CurrentAgent.Value = agentName;
        return new ScopeDisposable(prior);
    }

    private sealed class ScopeDisposable : IDisposable
    {
        private readonly string? _prior;
        private bool _disposed;

        public ScopeDisposable(string? prior)
        {
            _prior = prior;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                CurrentAgent.Value = _prior;
                _disposed = true;
            }
        }
    }
}
