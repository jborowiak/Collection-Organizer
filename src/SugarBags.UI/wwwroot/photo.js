// Photo helpers for the add-item flow. Browsers apply the photo's EXIF orientation when they show
// or draw it, as the server does, so corner shares mean the same on both sides.

export function createUrl(bytes, type) {
    return URL.createObjectURL(new Blob([bytes], { type }));
}

export function revokeUrl(url) {
    if (url) {
        URL.revokeObjectURL(url);
    }
}

async function load(url) {
    const image = new Image();
    image.src = url;
    await image.decode();
    return image;
}

function toBlob(canvas, quality) {
    return new Promise((resolve, reject) =>
        canvas.toBlob(b => b ? resolve(b) : reject(new Error('The image could not be encoded.')), 'image/jpeg', quality));
}

/**
 * A JPEG copy whose long side is at most maxSide pixels. Enough for finding the corners, which
 * are shares of the photo and so do not depend on its size; much quicker to send than the original.
 */
export async function downscale(url, maxSide) {
    const image = await load(url);
    const scale = Math.min(1, maxSide / Math.max(image.naturalWidth, image.naturalHeight));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
    canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
    canvas.getContext('2d').drawImage(image, 0, 0, canvas.width, canvas.height);
    return new Uint8Array(await (await toBlob(canvas, 0.9)).arrayBuffer());
}

/** Solves the 8x8 system for the homography that maps each `from` point onto its `to` point. */
function homography(from, to) {
    const a = [], b = [];
    for (let i = 0; i < 4; i++) {
        const [x, y] = from[i], [u, v] = to[i];
        a.push([x, y, 1, 0, 0, 0, -u * x, -u * y]); b.push(u);
        a.push([0, 0, 0, x, y, 1, -v * x, -v * y]); b.push(v);
    }
    for (let col = 0; col < 8; col++) {
        let pivot = col;
        for (let row = col + 1; row < 8; row++) {
            if (Math.abs(a[row][col]) > Math.abs(a[pivot][col])) pivot = row;
        }
        [a[col], a[pivot]] = [a[pivot], a[col]];
        [b[col], b[pivot]] = [b[pivot], b[col]];
        if (Math.abs(a[col][col]) < 1e-12) {
            throw new Error('The corners enclose no area.');
        }
        for (let row = 0; row < 8; row++) {
            if (row === col) continue;
            const f = a[row][col] / a[col][col];
            for (let k = col; k < 8; k++) a[row][k] -= f * a[col][k];
            b[row] -= f * b[col];
        }
    }
    return b.map((value, i) => value / a[i][i]);
}

const distance = (p, q) => Math.hypot(p[0] - q[0], p[1] - q[1]);

/**
 * The bag inside the four corners, flattened into a rectangle: as it stood in the photo (url), and
 * with its long side horizontal (compareUrl), as the server does for matching (PerspectiveWarper).
 * @param {number[]} corners Eight shares: x and y of top left, top right, bottom right, bottom left.
 * @returns {Promise<{url: string, compareUrl: string}>} Object URLs of JPEGs, the same one when
 * the bag is not upright; the caller revokes them.
 */
export async function flatten(url, corners, maxSide = 1200) {
    const image = await load(url);
    // Work on a copy of at most 2000 pixels: plenty for a preview, and quick to read.
    const sourceScale = Math.min(1, 2000 / Math.max(image.naturalWidth, image.naturalHeight));
    const source = document.createElement('canvas');
    source.width = Math.round(image.naturalWidth * sourceScale);
    source.height = Math.round(image.naturalHeight * sourceScale);
    const sourceContext = source.getContext('2d', { willReadFrequently: true });
    sourceContext.drawImage(image, 0, 0, source.width, source.height);
    const pixels = sourceContext.getImageData(0, 0, source.width, source.height).data;

    const quad = [0, 1, 2, 3].map(i => [corners[2 * i] * (source.width - 1), corners[2 * i + 1] * (source.height - 1)]);
    let width = Math.max(distance(quad[0], quad[1]), distance(quad[3], quad[2]));
    let height = Math.max(distance(quad[0], quad[3]), distance(quad[1], quad[2]));
    const scale = Math.min(1, maxSide / Math.max(width, height));
    width = Math.max(2, Math.round(width * scale));
    height = Math.max(2, Math.round(height * scale));

    // From each output pixel back to the photo.
    const h = homography([[0, 0], [width - 1, 0], [width - 1, height - 1], [0, height - 1]], quad);
    const output = new ImageData(width, height);
    const out = output.data;
    const sw = source.width, sh = source.height;
    for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
            const d = h[6] * x + h[7] * y + 1;
            let u = (h[0] * x + h[1] * y + h[2]) / d;
            let v = (h[3] * x + h[4] * y + h[5]) / d;
            u = Math.min(sw - 1.001, Math.max(0, u));
            v = Math.min(sh - 1.001, Math.max(0, v));
            const x0 = u | 0, y0 = v | 0, fx = u - x0, fy = v - y0;
            const i00 = (y0 * sw + x0) * 4, i10 = i00 + 4, i01 = i00 + sw * 4, i11 = i01 + 4;
            const o = (y * width + x) * 4;
            for (let c = 0; c < 3; c++) {
                const top = pixels[i00 + c] * (1 - fx) + pixels[i10 + c] * fx;
                const bottom = pixels[i01 + c] * (1 - fx) + pixels[i11 + c] * fx;
                out[o + c] = top * (1 - fy) + bottom * fy;
            }
            out[o + 3] = 255;
        }
    }

    const flat = document.createElement('canvas');
    flat.width = width;
    flat.height = height;
    flat.getContext('2d').putImageData(output, 0, 0);

    const flatUrl = URL.createObjectURL(await toBlob(flat, 0.9));
    if (height <= width) {
        return { url: flatUrl, compareUrl: flatUrl };
    }

    // Turned clockwise, like the server.
    const turned = document.createElement('canvas');
    turned.width = height;
    turned.height = width;
    const context = turned.getContext('2d');
    context.translate(height, 0);
    context.rotate(Math.PI / 2);
    context.drawImage(flat, 0, 0);

    return { url: flatUrl, compareUrl: URL.createObjectURL(await toBlob(turned, 0.9)) };
}
