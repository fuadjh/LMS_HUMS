(() => {
    const panelSelector = ".ra-draggable-dialog";
    const handleSelector = "[data-ra-dialog-handle]";
    const translateProperty = "--ra-dialog-translate";
    const offsets = new WeakMap();
    let drag = null;

    function offsetOf(panel) {
        return offsets.get(panel) ?? { x: 0, y: 0 };
    }

    function clampDelta(delta, start, end, handleStart, handleEnd, min, max) {
        // Keep the entire panel on screen when it fits. On a small viewport,
        // at least keep the handle reachable so users can move it again.
        if (end - start > max - min) {
            start = handleStart;
            end = handleEnd;
        }
        return Math.max(min - start, Math.min(max - end, delta));
    }

    function reset(panel) {
        offsets.delete(panel);
        panel.style.removeProperty(translateProperty);
    }

    function place(panel, handle, x, y) {
        const panelRect = panel.getBoundingClientRect();
        const grip = handle.getBoundingClientRect();
        if (!grip.width || !grip.height) return;

        const viewport = window.visualViewport;
        const left = viewport?.offsetLeft ?? 0;
        const top = viewport?.offsetTop ?? 0;
        const width = viewport?.width ?? document.documentElement.clientWidth;
        const height = viewport?.height ?? document.documentElement.clientHeight;
        if (width <= 0 || height <= 0) return;
        const gx = Math.min(8, width / 4);
        const gy = Math.min(8, height / 4);
        const current = offsetOf(panel);
        const nx = current.x + clampDelta(x - current.x, panelRect.left, panelRect.right,
            grip.left, grip.right, left + gx, left + width - gx);
        const ny = current.y + clampDelta(y - current.y, panelRect.top, panelRect.bottom,
            grip.top, grip.bottom, top + gy, top + height - gy);

        if (nx === current.x && ny === current.y) return;
        if (nx === 0 && ny === 0) {
            reset(panel);
        } else {
            offsets.set(panel, { x: nx, y: ny });
            panel.style.setProperty(translateProperty, `${nx}px ${ny}px`);
        }
    }

    function finish() {
        if (!drag) return;
        const { handle, pointerId } = drag;
        drag = null;
        handle.classList.remove("ra-dialog-dragging");
        if (handle.hasPointerCapture(pointerId)) handle.releasePointerCapture(pointerId);
    }

    document.addEventListener("pointerdown", event => {
        if (drag && !drag.handle.isConnected) finish();
        if (drag || !event.isPrimary || event.button !== 0 || !(event.target instanceof Element)) return;
        const handle = event.target.closest(handleSelector);
        if (!handle || event.target.closest("button, a, input, select, textarea, [contenteditable]")) return;
        const panel = handle.closest(panelSelector);
        if (!panel) return;

        handle.setPointerCapture(event.pointerId);
        const origin = offsetOf(panel);
        drag = { panel, handle, pointerId: event.pointerId, origin, x: event.clientX, y: event.clientY };
        handle.classList.add("ra-dialog-dragging");
        event.preventDefault();
    });

    document.addEventListener("pointermove", event => {
        if (!drag || event.pointerId !== drag.pointerId) return;
        const { panel, handle, origin, x, y } = drag;
        if (!handle.isConnected) {
            finish();
            return;
        }
        place(panel, handle, origin.x + event.clientX - x, origin.y + event.clientY - y);
    });

    function finishPointer(event) {
        if (drag && event.pointerId === drag.pointerId) finish();
    }

    for (const event of ["pointerup", "pointercancel", "lostpointercapture"]) {
        document.addEventListener(event, finishPointer, true);
    }
    window.addEventListener("blur", finish);

    // AppModal is rendered as a new DOM element on reopen. The native
    // reconnect dialog reuses its DOM element, so clear its offset on close.
    document.addEventListener("close", event => {
        if (!(event.target instanceof HTMLDialogElement) || !event.target.matches(panelSelector)) return;
        if (drag?.panel === event.target) finish();
        if (!event.target.open) reset(event.target);
    }, true);

    function constrainMovedDialogs() {
        for (const panel of document.querySelectorAll(panelSelector)) {
            const offset = offsets.get(panel);
            const handle = panel.querySelector(handleSelector);
            if (offset && handle) place(panel, handle, offset.x, offset.y);
        }
    }

    window.addEventListener("resize", constrainMovedDialogs);
    window.visualViewport?.addEventListener("resize", constrainMovedDialogs);
})();
