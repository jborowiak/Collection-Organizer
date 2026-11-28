// Four draggable corners over a photo, like a document scanner (FR-21). Positions are shares of
// the photo (0..1), so the editor works at any size. While a corner is dragged, a magnifier above
// the finger shows the spot under it.

const svgNs = 'http://www.w3.org/2000/svg';
const Zoom = 2.5;
const LoupeSize = 120;

/** Clockwise from the top left, so that a crossed-over shape is set right when let go. */
function ordered(points) {
    const cx = points.reduce((s, p) => s + p[0], 0) / 4;
    const cy = points.reduce((s, p) => s + p[1], 0) / 4;
    const sorted = [...points].sort((p, q) => Math.atan2(p[1] - cy, p[0] - cx) - Math.atan2(q[1] - cy, q[0] - cx));
    let start = 0;
    sorted.forEach((p, i) => { if (p[0] + p[1] < sorted[start][0] + sorted[start][1]) start = i; });
    return [...sorted.slice(start), ...sorted.slice(0, start)];
}

/**
 * @param {HTMLElement} stage Wraps the photo exactly (position: relative); its first child is the img.
 * @param {number[]} corners Eight shares: x and y of top left, top right, bottom right, bottom left.
 * @param dotNet Receives OnCornersChanged(number[]) after each drag.
 */
export function attach(stage, corners, dotNet) {
    const image = stage.querySelector('img');
    let points = [0, 1, 2, 3].map(i => [corners[2 * i], corners[2 * i + 1]]);

    const svg = document.createElementNS(svgNs, 'svg');
    svg.setAttribute('viewBox', '0 0 100 100');
    svg.setAttribute('preserveAspectRatio', 'none');
    svg.setAttribute('class', 'corner-overlay');
    const shade = document.createElementNS(svgNs, 'path');
    shade.setAttribute('fill-rule', 'evenodd');
    shade.setAttribute('class', 'corner-shade');
    const outline = document.createElementNS(svgNs, 'polygon');
    outline.setAttribute('class', 'corner-outline');
    outline.setAttribute('vector-effect', 'non-scaling-stroke');
    svg.append(shade, outline);
    stage.append(svg);

    const handles = points.map((_, i) => {
        const handle = document.createElement('div');
        handle.className = 'corner-handle';
        handle.setAttribute('role', 'slider');
        handle.setAttribute('aria-label', ['Top left corner', 'Top right corner', 'Bottom right corner', 'Bottom left corner'][i]);
        stage.append(handle);
        return handle;
    });

    const loupe = document.createElement('div');
    loupe.className = 'corner-loupe';
    stage.append(loupe);

    const draw = () => {
        const pct = points.map(p => [p[0] * 100, p[1] * 100]);
        outline.setAttribute('points', pct.map(p => p.join(',')).join(' '));
        shade.setAttribute('d', `M0,0H100V100H0Z M${pct.map(p => p.join(',')).join(' L')}Z`);
        handles.forEach((handle, i) => {
            handle.style.left = `${pct[i][0]}%`;
            handle.style.top = `${pct[i][1]}%`;
        });
    };

    const showLoupe = point => {
        const w = stage.clientWidth, h = stage.clientHeight;
        const px = point[0] * w, py = point[1] * h;
        loupe.style.display = 'block';
        loupe.style.backgroundImage = `url("${image.src}")`;
        loupe.style.backgroundSize = `${w * Zoom}px ${h * Zoom}px`;
        loupe.style.backgroundPosition = `${LoupeSize / 2 - px * Zoom}px ${LoupeSize / 2 - py * Zoom}px`;
        // Above the finger; below it when the corner is near the top.
        const above = py - LoupeSize - 40;
        loupe.style.left = `${Math.min(w - LoupeSize, Math.max(0, px - LoupeSize / 2))}px`;
        loupe.style.top = `${above >= -stage.getBoundingClientRect().top + 8 ? above : py + 40}px`;
    };

    let dragging = null;

    const onDown = e => {
        const index = handles.indexOf(e.target);
        if (index < 0) return;
        e.preventDefault();
        e.target.setPointerCapture(e.pointerId);
        const rect = stage.getBoundingClientRect();
        // Keep the distance between finger and corner, so the corner does not jump under the finger.
        dragging = {
            index,
            pointerId: e.pointerId,
            dx: points[index][0] - (e.clientX - rect.left) / rect.width,
            dy: points[index][1] - (e.clientY - rect.top) / rect.height,
        };
        handles[index].classList.add('active');
        showLoupe(points[index]);
    };

    const onMove = e => {
        if (!dragging || e.pointerId !== dragging.pointerId) return;
        const rect = stage.getBoundingClientRect();
        const x = Math.min(1, Math.max(0, (e.clientX - rect.left) / rect.width + dragging.dx));
        const y = Math.min(1, Math.max(0, (e.clientY - rect.top) / rect.height + dragging.dy));
        points[dragging.index] = [x, y];
        draw();
        showLoupe(points[dragging.index]);
    };

    const onUp = e => {
        if (!dragging || e.pointerId !== dragging.pointerId) return;
        handles[dragging.index].classList.remove('active');
        dragging = null;
        loupe.style.display = 'none';
        points = ordered(points);
        draw();
        dotNet.invokeMethodAsync('OnCornersChanged', points.flat());
    };

    stage.addEventListener('pointerdown', onDown);
    stage.addEventListener('pointermove', onMove);
    stage.addEventListener('pointerup', onUp);
    stage.addEventListener('pointercancel', onUp);
    draw();

    return {
        set: values => { points = [0, 1, 2, 3].map(i => [values[2 * i], values[2 * i + 1]]); draw(); },
        dispose: () => {
            stage.removeEventListener('pointerdown', onDown);
            stage.removeEventListener('pointermove', onMove);
            stage.removeEventListener('pointerup', onUp);
            stage.removeEventListener('pointercancel', onUp);
            svg.remove();
            loupe.remove();
            handles.forEach(h => h.remove());
        },
    };
}
