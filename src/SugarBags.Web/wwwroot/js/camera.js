// Browser side of BrowserCameraService: opens the camera or the file picker and returns the chosen photo.
window.sugarBagsCamera = {
    /**
     * @param {boolean} camera true for the rear camera (on a phone), false for the photo/file picker.
     * @returns {Promise<{name: string, type: string, bytes: Uint8Array} | null>} null when cancelled.
     */
    pickPhoto(camera) {
        return new Promise((resolve, reject) => {
            const input = document.createElement('input');
            input.type = 'file';
            input.accept = 'image/*';
            if (camera) {
                input.setAttribute('capture', 'environment');
            }
            input.style.display = 'none';

            const finish = () => input.remove();
            input.addEventListener('cancel', () => { finish(); resolve(null); });
            input.addEventListener('change', async () => {
                const file = input.files && input.files[0];
                finish();
                if (!file) {
                    resolve(null);
                    return;
                }
                try {
                    const bytes = new Uint8Array(await file.arrayBuffer());
                    resolve({ name: file.name, type: file.type, bytes });
                } catch (e) {
                    reject(e);
                }
            });

            // Some browsers only open inputs that are part of the page.
            document.body.appendChild(input);
            input.click();
        });
    }
};
