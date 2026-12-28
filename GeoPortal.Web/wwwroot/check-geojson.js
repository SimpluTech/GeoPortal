class GeoJsonCheck extends HTMLElement {
    connectedCallback() {
        const get = id => this.querySelector('#' + id);
        const picker = get('geo-file');
        const validate = get('validate');
        const cancel = get('cancel');
        const status = get('status');
        const result = get('result');
        const download = get('download');
        const clear = () => {
            result.hidden = true;
            if (download.hasAttribute('href')) URL.revokeObjectURL(download.href);
            download.removeAttribute('href');
        };
        const select = () => {
            clear();
            const file = picker.files[0];
            get('selection').textContent = file ? file.name + ' · ' + file.size.toLocaleString() + ' bytes' : '';
            const problem = !file ? '' :
                !file.name.toLowerCase().endsWith('.geojson') ? 'Select a .geojson file.' :
                !file.size ? 'This file is empty. Choose another file.' :
                file.size > 16777216 ? 'Choose a file no larger than 16 MiB.' : '';
            status.textContent = problem;
            validate.disabled = !file || !!problem;
        };
        picker.onchange = select;
        select();
        cancel.onclick = () => this.request?.abort();
        this.dispose = () => {
            this.request?.abort();
            this.request = null;
            clear();
        };
        validate.onclick = async () => {
            if (this.request || validate.disabled) return;
            clear();
            const controller = this.request = new AbortController();
            picker.disabled = validate.disabled = true;
            cancel.hidden = false;
            status.textContent = 'Checking structure and topology…';
            try {
                const pilot = this.dataset.pilot === 'yes';
                const api = pilot ? '' : (location.protocol === 'https:' ? 'https://localhost:7190' : 'http://localhost:5075');
                const headers = { 'Content-Type': 'application/geo+json' };
                if (pilot) headers['X-CSRF'] = this.querySelector('input[type=hidden]').value;
                const response = await fetch(api + '/api/geojson/validate', {
                    method: 'POST', headers,
                    credentials: pilot ? 'same-origin' : 'omit', redirect: 'error', body: picker.files[0], signal: controller.signal
                });
                if ([401, 403, 429, 504].includes(response.status)) {
                    status.textContent = response.status === 429 ? 'Too many requests. Wait a minute and retry.' :
                        response.status === 504 ? 'Validation timed out. Try a smaller file.' :
                        'Access expired or denied. Reload the page to sign in.';
                    return;
                }
                const body = await response.blob();
                const report = JSON.parse(await body.text());
                controller.signal.throwIfAborted();
                if (![200, 400].includes(response.status) || report.schemaVersion !== '1.0') {
                    status.textContent = report.detail || 'Validation failed. Try again.';
                    return;
                }
                const limited = report.topology.status === 'limited';
                const title = report.valid ? 'Valid for this profile' : limited ? 'Check incomplete' : 'Invalid for this profile';
                get('outcome').textContent = title;
                const summary = report.summary;
                get('summary').textContent = summary ?
                    summary.geometryType + ' · Features ' + summary.features + ' · Positions ' + summary.positions : '';
                for (const key of ['structure', 'topology']) {
                    const finding = report[key];
                    get(key).textContent = finding.status.toUpperCase() + ' · ' + finding.message + ' (' + finding.code + ')';
                }
                get('scope').textContent = report.limitations;
                download.href = URL.createObjectURL(body);
                result.classList.toggle('valid', report.valid);
                result.hidden = false;
                status.textContent = title + '. Report ready below.';
            } catch {
                status.textContent = controller.signal.aborted ? 'Cancelled. Select Validate to retry.' :
                    'Could not validate the file. Check your connection and try again.';
            } finally {
                if (this.request === controller) {
                    this.request = null;
                    picker.disabled = validate.disabled = false;
                    cancel.hidden = true;
                }
            }
        };
    }

    disconnectedCallback() {
        this.dispose?.();
    }
}

customElements.define('geojson-check', GeoJsonCheck);
