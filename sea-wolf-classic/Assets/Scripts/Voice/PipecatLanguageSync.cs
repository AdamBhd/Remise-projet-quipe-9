using System;

namespace SeaWolf.Voice
{
    public enum VoiceLanguageState { Checking, Switching, Ready, Unavailable, Legacy }

    /// <summary>Synchronizes the saved arcade language with one ready RTVI peer.</summary>
    public sealed class PipecatLanguageSync
    {
        // PixelPilot allows up to 300 seconds to finish an old turn and apply a change.
        private const double SetTimeoutSeconds = 315;
        private const double QueryTimeoutSeconds = 5;
        private const double RecheckSeconds = 2;
        private const int MaxUnansweredQueries = 3;

        private sealed class SetRequest
        {
            public string Id { get; } = Guid.NewGuid().ToString("N");
            public string Language { get; }
            public double Deadline { get; set; }
            public bool Replayed { get; set; }

            public SetRequest(string language, double deadline)
            {
                Language = language;
                Deadline = deadline;
            }
        }

        private readonly Func<string, bool> send;
        private readonly Action<string, bool> reportError;
        private string confirmedLanguage;
        private string rejectedLanguage;
        private bool retriedChange;
        private double nextSetAt;
        private SetRequest pendingSet;
        private bool queryRequired;
        private string queryId;
        private double queryDeadline;
        private double queryUntil;
        private double nextQueryAt;
        private int unansweredQueries;
        private bool requireGripRelease;
        private bool languageSupported;
        private bool legacyMode;
        private bool forceVerification;
        public string LastRuntimeRequestId { get; private set; }
        public string LastRuntimeLanguage { get; private set; }
        public void RequireRuntimeVerification() { forceVerification = true; }

        public PipecatLanguageSync(Func<string, bool> send, Action<string, bool> reportError)
        {
            this.send = send;
            this.reportError = reportError;
        }

        public string DesiredLanguage { get; private set; }
        public bool IsSynchronized => confirmedLanguage != null && confirmedLanguage == DesiredLanguage &&
            pendingSet == null && !queryRequired && !forceVerification;
        // Legacy agents can converse without confirming a language selected by Unity.
        public bool CanTransmit => IsSynchronized || legacyMode;

        public VoiceLanguageState State
        {
            get
            {
                if (legacyMode) return VoiceLanguageState.Legacy;
                if (IsSynchronized) return VoiceLanguageState.Ready;
                if (pendingSet != null) return VoiceLanguageState.Switching;
                if (queryRequired)
                    return confirmedLanguage == null ? VoiceLanguageState.Checking : VoiceLanguageState.Switching;
                if (confirmedLanguage != null && DesiredLanguage != rejectedLanguage && PipecatProtocol.IsLanguage(DesiredLanguage))
                    return VoiceLanguageState.Switching;
                return VoiceLanguageState.Unavailable;
            }
        }

        public bool SetDesiredLanguage(string language)
        {
            if (language == DesiredLanguage) return false;
            DesiredLanguage = language;
            rejectedLanguage = null;
            retriedChange = false;
            nextSetAt = 0;
            return true;
        }

        public void OnBotReady(double now)
        {
            legacyMode = false;
            BeginQuery(now, SetTimeoutSeconds);
        }

        public void Disconnect(bool wasTransmitting)
        {
            forceVerification = false;
            LastRuntimeRequestId = LastRuntimeLanguage = null;
            // An interrupted grip must be released even if the peer reconnects quickly.
            requireGripRelease |= wasTransmitting;
            confirmedLanguage = null;
            languageSupported = false;
            legacyMode = false;
            pendingSet = null;
            queryRequired = false;
            queryId = null;
            rejectedLanguage = null;
            retriedChange = false;
            nextSetAt = 0;
        }

        public bool AllowGrip(bool held)
        {
            if (!held)
            {
                requireGripRelease = false;
                return false;
            }
            if (!CanTransmit) requireGripRelease = true;
            return !requireGripRelease;
        }

        public void Tick(double now, bool microphoneTransmitting)
        {
            if (legacyMode) return;
            if (pendingSet != null && now >= pendingSet.Deadline && !queryRequired)
                BeginQuery(now, 3 * QueryTimeoutSeconds);

            if (queryRequired)
            {
                TickQuery(now);
                return;
            }

            // Finish an utterance already on the wire before asking PixelPilot to change profiles.
            if (microphoneTransmitting || pendingSet != null || confirmedLanguage == null ||
                !PipecatProtocol.IsLanguage(DesiredLanguage) || IsSynchronized ||
                DesiredLanguage == rejectedLanguage || now < nextSetAt)
                return;

            pendingSet = new SetRequest(DesiredLanguage, now + SetTimeoutSeconds);
            forceVerification = false;
            SendSet();
        }

        private void BeginQuery(double now, double waitSeconds)
        {
            queryRequired = true;
            queryId = null;
            unansweredQueries = 0;
            queryUntil = now + waitSeconds;
            nextQueryAt = now;
        }

        private void TickQuery(double now)
        {
            if (now >= queryUntil ||
                (queryId != null && now >= queryDeadline && unansweredQueries >= MaxUnansweredQueries))
            {
                if (!languageSupported && pendingSet == null)
                    UseLegacyAgent();
                else
                    Stop("language.query-timeout", reconnect: true);
                return;
            }
            if ((queryId != null && now < queryDeadline) || now < nextQueryAt) return;

            queryId = Guid.NewGuid().ToString("N");
            queryDeadline = now + QueryTimeoutSeconds;
            unansweredQueries++;
            if (!send(PipecatProtocol.GetLanguage(queryId))) Stop("language.send-failed", reconnect: true);
        }

        private void UseLegacyAgent()
        {
            // Keep the last query ID so a late capable reply can restore synchronization.
            // Do not invent a confirmed language or send more language commands.
            queryRequired = false;
            legacyMode = true;
        }

        private void SendSet()
        {
            LastRuntimeRequestId = pendingSet.Id;
            LastRuntimeLanguage = pendingSet.Language;
            if (!send(PipecatProtocol.SetLanguage(pendingSet.Id, pendingSet.Language)))
                Stop("language.send-failed", reconnect: true);
        }

        public bool HandleResponse(string json, double now)
        {
            if (pendingSet == null && queryId == null) return false;
            if (PipecatProtocol.IsErrorResponseFor(json, queryId))
            {
                if (!languageSupported && pendingSet == null)
                    UseLegacyAgent();
                else
                    Stop("language.query-failed", reconnect: true);
                return true;
            }
            if (pendingSet != null && PipecatProtocol.IsErrorResponseFor(json, pendingSet.Id))
            {
                Stop("language.change-rejected", reconnect: true);
                return true;
            }
            if (!PipecatProtocol.TryLanguageResponse(json, out var response)) return false;

            if (response.Type == PipecatProtocol.GetLanguageType && response.Id == queryId)
            {
                languageSupported = true;
                legacyMode = false;
                HandleQueryResponse(response, now);
                return true;
            }

            if (response.Type != PipecatProtocol.SetLanguageType || pendingSet == null ||
                response.Id != pendingSet.Id || (response.Ok && response.Language != pendingSet.Language))
                return false;

            var request = pendingSet;
            pendingSet = null;
            if (response.Ok)
            {
                if (request.Replayed)
                    BeginQuery(now, SetTimeoutSeconds); // A replay describes the original operation.
                else
                    Confirm(response.Language);
                return true;
            }

            if (response.ReconnectRequired)
            {
                Stop(response.Code, reconnect: true);
                return true;
            }

            bool retryable = response.Code == "language-change-timeout" || response.Code == "language-change-in-progress";
            if (retryable && DesiredLanguage == request.Language && !retriedChange)
            {
                retriedChange = true;
                nextSetAt = now + RecheckSeconds;
            }
            else
            {
                // Avoid looping on the same failed change.
                rejectedLanguage = request.Language;
            }

            BeginQuery(now, SetTimeoutSeconds);
            reportError(response.Code, false);
            return true;
        }

        private void HandleQueryResponse(PipecatLanguageResponse response, double now)
        {
            queryId = null;
            if (!response.Ok)
            {
                Stop(response.Code, response.ReconnectRequired || pendingSet != null);
                return;
            }

            confirmedLanguage = response.Language;
            unansweredQueries = 0;
            if (response.Status == "changing" || response.PendingLanguage != null)
            {
                nextQueryAt = now + RecheckSeconds;
                return;
            }

            Confirm(response.Language);
            if (pendingSet == null) return;

            if (pendingSet.Language == confirmedLanguage || pendingSet.Language != DesiredLanguage)
            {
                pendingSet = null;
                return;
            }
            if (pendingSet.Replayed)
            {
                Stop("language.unconfirmed", reconnect: true);
                return;
            }

            pendingSet.Replayed = true;
            pendingSet.Deadline = now + 2 * QueryTimeoutSeconds;
            SendSet();
        }

        private void Confirm(string language)
        {
            confirmedLanguage = language;
            queryRequired = false;
            queryId = null;
        }

        private void Stop(string code, bool reconnect)
        {
            Disconnect(wasTransmitting: false);
            reportError(code, reconnect);
        }
    }
}
