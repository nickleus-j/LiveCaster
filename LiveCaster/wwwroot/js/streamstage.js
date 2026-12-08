(() => {
    "use strict";
    const page = document.querySelector("#watchVideo") ? "watch"
        : document.querySelector("#hostVideo") ? "host"
            : "home";
    const RTC_CONFIG = { iceServers: [{ urls: "stun:stun.l.google.com:19302" }] };

    // ---------- shared UI ----------
    const toastEl = document.getElementById("toast");
    let toastTimer = null;

    function showToast(msg) {
        if (!toastEl) return;
        toastEl.textContent = msg;
        toastEl.classList.add("show");
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2600);
    }

    function applyOverlays(capEl, wmEl, state) {
        if (!capEl || !wmEl) return;
        const caption = (state?.caption ?? "").trim();
        const watermark = (state?.watermark ?? "").trim();
        const pos = state?.wmPos || "br";

        capEl.textContent = caption;
        capEl.hidden = !caption;

        wmEl.textContent = watermark;
        wmEl.hidden = !watermark;
        wmEl.className = `overlay-watermark wm-${pos}`;
    }

    function waitIceComplete(pc) {
        return new Promise((resolve) => {
            if (pc.iceGatheringState === "complete") {
                resolve();
                return;
            }
            const done = () => {
                cleanup();
                resolve();
            };
            const timer = setTimeout(done, 3500);
            function cleanup() {
                clearTimeout(timer);
                pc.removeEventListener("icegatheringstatechange", onChange);
            }
            function onChange() {
                if (pc.iceGatheringState === "complete") done();
            }
            pc.addEventListener("icegatheringstatechange", onChange);
        });
    }

    function randomCode() {
        const chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return Array.from({ length: 6 }, () => chars[Math.floor(Math.random() * chars.length)]).join("");
    }

    function cleanCode(raw) {
        if (!raw) return "";
        const match = String(raw).trim().match(/(?:code=)?([A-HJ-NP-Z2-9]{6})\s*$/i);
        return match ? match[1].toUpperCase() : "";
    }

    // ---------- SignalR connection ----------
    const conn = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/stream")
        .withAutomaticReconnect()
        .build();

    // ============================================================
    //  PRESENTER PAGE
    // ============================================================
    if (page === "host") {
        const stageNameInput = document.getElementById("stageNameInput");
        const optAudio = document.getElementById("optAudio");
        const optVideo = document.getElementById("optVideo");
        const goLiveBtn = document.getElementById("goLiveBtn");
        const endLiveBtn = document.getElementById("endLiveBtn");
        const captionInput = document.getElementById("captionInput");
        const watermarkInput = document.getElementById("watermarkInput");
        const watermarkPos = document.getElementById("watermarkPos");
        const shareUrlInput = document.getElementById("shareUrlInput");
        const copyLinkBtn = document.getElementById("copyLinkBtn");
        const hostHeading = document.getElementById("hostHeading");
        const hostLiveBadge = document.getElementById("hostLiveBadge");
        const hostCodeDisplay = document.getElementById("hostCodeDisplay");
        const hostVideo = document.getElementById("hostVideo");
        const hostAudioOnlyBadge = document.getElementById("hostAudioOnlyBadge");
        const hostCaption = document.getElementById("hostCaption");
        const hostWatermark = document.getElementById("hostWatermark");
        const hostOfflineOverlay = document.getElementById("hostOfflineOverlay");
        const hostPeerCount = document.getElementById("hostPeerCount");

        const hostState = { code: randomCode(), live: false, audio: true, video: true };
        let localStream = null;
        const peers = new Map(); // watcherConnectionId -> RTCPeerConnection
        let heartbeat = null;

        function publicState() {
            return {
                code: hostState.code,
                stageName: stageNameInput.value.trim() || "Presenter",
                live: hostState.live,
                audio: hostState.audio,
                video: hostState.video,
                caption: captionInput.value,
                watermark: watermarkInput.value,
                wmPos: watermarkPos.value
            };
        }

        function shareLink() {
            return `${location.origin}/Watch?code=${hostState.code}`;
        }

        function refreshPreview() {
            const name = stageNameInput.value.trim();
            hostHeading.textContent = name ? `${name} — Presenter` : "Presenter Studio";
            hostLiveBadge.hidden = !hostState.live;
            goLiveBtn.hidden = hostState.live;
            endLiveBtn.hidden = !hostState.live;
            hostOfflineOverlay.hidden = hostState.live;
            hostAudioOnlyBadge.hidden = !(hostState.live && !hostState.video);
            applyOverlays(hostCaption, hostWatermark, publicState());
        }

        function updatePeerCount() {
            const count = peers.size;
            hostPeerCount.textContent = `${count} audience ${count === 1 ? "peer" : "peers"}`;
        }

        async function publish() {
            if (!hostState.live) return;
            try {
                await conn.invoke("PublishState", publicState());
            } catch {
                // Reconnecting; next heartbeat will retry
            }
        }

        async function createOfferForWatcher(watcherId) {
            if (!hostState.live || !localStream) return;

            const existing = peers.get(watcherId);
            if (
                existing &&
                existing.signalingState !== "closed" &&
                !["failed", "disconnected", "closed"].includes(existing.connectionState)
            ) {
                return; // already negotiating/connected with this viewer — do nothing
            }
            if (existing) { existing.close(); peers.delete(watcherId); }

            const pc = new RTCPeerConnection(RTC_CONFIG);
            peers.set(watcherId, pc);
            updatePeerCount();

            pc.addEventListener("connectionstatechange", () => {
                if (["disconnected", "failed", "closed"].includes(pc.connectionState) && peers.get(watcherId) === pc) {
                    peers.delete(watcherId);
                    updatePeerCount();
                }
            });

            for (const track of localStream.getTracks()) {
                pc.addTrack(track, localStream);
            }

            const offer = await pc.createOffer();
            await pc.setLocalDescription(offer);
            await waitIceComplete(pc);

            await conn.invoke(
                "SendOffer",
                watcherId,
                JSON.stringify({ type: pc.localDescription.type, sdp: pc.localDescription.sdp })
            );
        }

        async function goLive() {
            const name = stageNameInput.value.trim();
            if (!name) {
                showToast("Please enter a stage name first.");
                stageNameInput.focus();
                return;
            }

            const wantAudio = optAudio.checked;
            const wantVideo = optVideo.checked;
            if (!wantAudio && !wantVideo) {
                showToast("Select audio, video, or both.");
                return;
            }

            try {
                localStream = await navigator.mediaDevices.getUserMedia({
                    audio: wantAudio,
                    video: wantVideo ? { width: { ideal: 1280 }, height: { ideal: 720 } } : false
                });
            } catch (err) {
                showToast(`Media access failed: ${err.message}`);
                return;
            }

            hostState.audio = wantAudio;
            hostState.video = wantVideo;
            hostState.live = true;

            hostVideo.srcObject = localStream;
            hostCodeDisplay.textContent = hostState.code;
            shareUrlInput.value = shareLink();
            refreshPreview();

            await conn.invoke("RegisterPresenter", hostState.code);
            await publish();

            clearInterval(heartbeat);
            heartbeat = setInterval(publish, 2000);
            showToast("You are now live.");
        }

        async function endBroadcast() {
            clearInterval(heartbeat);
            localStream?.getTracks().forEach((track) => track.stop());
            localStream = null;
            hostVideo.srcObject = null;

            for (const pc of peers.values()) pc.close();
            peers.clear();
            updatePeerCount();

            hostState.live = false;
            refreshPreview();
            try {
                await conn.invoke("EndBroadcast", hostState.code);
            } catch {
                // Ignore if hub connection is already closed
            }
            showToast("Broadcast ended.");
        }

        conn.on("watcher-joined", (watcherId) => {
            createOfferForWatcher(watcherId).catch(console.error);
        });

        conn.on("answer", async (watcherId, sdpJson) => {
            const pc = peers.get(watcherId);
            if (!pc) return;
            try {
                await pc.setRemoteDescription(JSON.parse(sdpJson));
            } catch {
                // Ignore malformed or out-of-order SDP
            }
        });

        goLiveBtn.addEventListener("click", () => {
            goLive().catch(console.error);
        });
        endLiveBtn.addEventListener("click", () => {
            endBroadcast().catch(console.error);
        });
        copyLinkBtn.addEventListener("click", async () => {
            const val = shareUrlInput.value;
            try {
                await navigator.clipboard.writeText(val);
                showToast("Session link copied.");
            } catch {
                shareUrlInput.select();
                showToast("Select and copy the link.");
            }
        });

        for (const el of [stageNameInput, captionInput, watermarkInput]) {
            el.addEventListener("input", refreshPreview);
        }
        watermarkPos.addEventListener("change", refreshPreview);

        hostCodeDisplay.textContent = hostState.code;
        shareUrlInput.value = shareLink();
        refreshPreview();

        conn.start().catch(() => showToast("Could not reach the server."));
    }

    // ============================================================
    //  WATCH PAGE
    // ============================================================
    if (page === "watch") {
        const watchStageTitle = document.getElementById("watchStageTitle");
        const watchLiveBadge = document.getElementById("watchLiveBadge");
        const watchCodeDisplay = document.getElementById("watchCodeDisplay");
        const watchVideo = document.getElementById("watchVideo");
        const watchAudioOnlyBadge = document.getElementById("watchAudioOnlyBadge");
        const watchCaption = document.getElementById("watchCaption");
        const watchWatermark = document.getElementById("watchWatermark");
        const watchNotLive = document.getElementById("watchNotLive");
        const watchNotLiveMsg = document.getElementById("watchNotLiveMsg");
        const watchConnectionStatus = document.getElementById("watchConnectionStatus");

        const code = cleanCode(window.SS_RAW_CODE);
        if (!code) {
            watchNotLiveMsg.textContent = "No valid session code in the link. Go back and paste a 6-character session ID.";
        }

        const watchState = { isLive: false, lastBeat: 0, lastSession: null, pc: null };

        function closePC() {
            watchState.pc?.close();
            watchState.pc = null;
            watchVideo.srcObject = null;
        }

        function renderNotLive(sessionInfo) {
            watchState.isLive = false;
            closePC();
            watchLiveBadge.hidden = true;
            watchAudioOnlyBadge.hidden = true;
            watchCaption.hidden = true;
            watchWatermark.hidden = true;
            watchNotLive.hidden = false;

            const name = sessionInfo?.stageName || null;
            watchStageTitle.textContent = name ? `${name} — Session` : "Session";
            watchNotLiveMsg.textContent = name
                ? `${name} is not live right now. This screen updates automatically when the session starts.`
                : "This session is not live right now. The presenter may not have started yet or may have ended the stream.";
            watchConnectionStatus.textContent = "Session not live";
        }

        function renderLive(state) {
            const wasLive = watchState.isLive;
            watchState.isLive = true;
            watchState.lastBeat = Date.now();
            watchState.lastSession = state;

            watchStageTitle.textContent = state.stageName || "Live Presenter";
            watchLiveBadge.hidden = false;
            watchNotLive.hidden = true;
            watchAudioOnlyBadge.hidden = Boolean(state.video);
            applyOverlays(watchCaption, watchWatermark, state);

            if (!wasLive || !watchState.pc) {
                watchConnectionStatus.textContent = "Connecting stream…";
                conn.invoke("WatcherHello", code).catch(console.error);
            }
            if (!watchState.pc && !watchState.helloPending) {
                $("#watchConnectionStatus").textContent = "Connecting stream…";
                watchState.helloPending = true;
                setTimeout(() => { watchState.helloPending = false; }, 4000);
                conn.invoke("WatcherHello", code).catch(console.error);
            }
        }

        conn.on("session-state", (s) => {
            watchCodeDisplay.textContent = code;
            if (s?.live) renderLive(s);
            else renderNotLive(s);
        });
        conn.on("session-not-live", () => {
            watchCodeDisplay.textContent = code;
            renderNotLive(watchState.lastSession);
        });
        conn.on("session-ended", () => renderNotLive(watchState.lastSession));

        conn.on("offer", async (sdpJson) => {
            if (!code) return;
            closePC();

            const pc = new RTCPeerConnection(RTC_CONFIG);
            watchState.pc = pc;
            const stream = new MediaStream();

            pc.addEventListener("track", (e) => {
                const src = e.streams?.[0] ?? (stream.addTrack(e.track), stream);
                watchVideo.srcObject = src;
                watchVideo.play().catch(() => {});
                watchConnectionStatus.textContent = "Connected live";
            });
            pc.addEventListener("connectionstatechange", () => {
                if (pc.connectionState === "connected") {
                    watchConnectionStatus.textContent = "Connected live";
                } else if (["failed", "disconnected"].includes(pc.connectionState)) {
                    watchConnectionStatus.textContent = "Reconnecting…";
                }
            });

            await pc.setRemoteDescription(JSON.parse(sdpJson));
            const answer = await pc.createAnswer();
            await pc.setLocalDescription(answer);
            await waitIceComplete(pc);
            await conn.invoke(
                "SendAnswer",
                code,
                JSON.stringify({ type: pc.localDescription.type, sdp: pc.localDescription.sdp })
            );
        });

        // Heartbeat watchdog: presenter stops publishing -> show "session not live".
        setInterval(() => {
            if (watchState.isLive && Date.now() - watchState.lastBeat > 5000) {
                renderNotLive(watchState.lastSession);
            }
        }, 1500);

        watchCodeDisplay.textContent = code || "—";

        conn.start()
            .then(() => code && conn.invoke("WatcherHello", code).catch(console.error))
            .catch(() => showToast("Could not reach the server."));
    }
})();