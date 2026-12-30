const gscCart = {
    items: [],
    isSubmitting: false,

    getServiceFee() {
        const panel = document.getElementById('cart-panel');
        const parsed = panel ? parseFloat(panel.dataset.serviceFee) : 0;
        return Number.isFinite(parsed) ? parsed : 0;
    },

    formatEgp(amount) {
        return Number.isInteger(amount)
            ? amount.toLocaleString()
            : amount.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    },

    onPaymentMethodChange() {
        const method = document.getElementById('paymentMethod')?.value || '';
        const walletBox = document.getElementById('wallet-payment-box');
        const instaBox = document.getElementById('instapay-payment-box');
        const proofBox = document.getElementById('proof-upload-box');
        const proofInput = document.getElementById('paymentProofFile');

        const isWallet = method === 'Digital Wallet';
        const isInstaPay = method === 'InstaPay';
        const needsProof = isWallet || isInstaPay;

        walletBox?.classList.toggle('d-none', !isWallet);
        instaBox?.classList.toggle('d-none', !isInstaPay);
        proofBox?.classList.toggle('d-none', !needsProof);
        if (proofInput) {
            proofInput.required = needsProof;
            if (!needsProof) {
                proofInput.value = '';
                this.previewProof(proofInput);
            }
        }
    },

    previewProof(input) {
        const wrap = document.getElementById('proof-preview-wrap');
        const img = document.getElementById('proof-preview-img');
        if (!wrap || !img) return;
        if (input?.files && input.files[0]) {
            const reader = new FileReader();
            reader.onload = e => {
                img.src = e.target.result;
                wrap.classList.remove('d-none');
            };
            reader.readAsDataURL(input.files[0]);
        } else {
            img.src = '';
            wrap.classList.add('d-none');
        }
    },

    async copyText(text, btn) {
        if (!text) return;
        try {
            await navigator.clipboard.writeText(text);
            if (btn) {
                const orig = btn.innerHTML;
                btn.innerHTML = '<i class="bi bi-check2 text-success"></i>';
                setTimeout(() => { btn.innerHTML = orig; }, 1400);
            }
        } catch { /* clipboard unavailable */ }
    },

    addFromButton(btn) {
        const id = parseInt(btn.dataset.itemId, 10);
        const name = btn.dataset.itemName || '';
        const price = parseFloat(btn.dataset.itemPrice);
        if (!Number.isFinite(id) || !Number.isFinite(price)) return;
        this.add(id, name, price);
    },

    add(id, name, price) {
        const found = this.items.find(x => x.menuItemId === id);
        if (found) {
            if (found.quantity < 99) found.quantity += 1;
        } else {
            this.items.push({ menuItemId: id, name, price, quantity: 1 });
        }
        this.render();
    },

    decrement(id) {
        const found = this.items.find(x => x.menuItemId === id);
        if (!found) return;
        if (found.quantity > 1) found.quantity -= 1;
        else this.items = this.items.filter(x => x.menuItemId !== id);
        this.render();
    },

    remove(id) {
        this.items = this.items.filter(x => x.menuItemId !== id);
        this.render();
    },

    showAlert(container, type, message, orderConfirmation) {
        container.textContent = '';
        const div = document.createElement('div');
        div.className = `alert alert-${type} small mb-0`;
        if (orderConfirmation) {
            const p = document.createElement('div');
            p.appendChild(document.createTextNode('Order '));
            const strong = document.createElement('strong');
            strong.textContent = orderConfirmation.orderNumber;
            p.appendChild(strong);
            p.appendChild(document.createTextNode(
                ` submitted! Total: ${this.formatEgp(Number(orderConfirmation.totalEGP))} EGP. Status: `));
            const st = document.createElement('strong');
            st.textContent = orderConfirmation.status;
            p.appendChild(st);
            p.appendChild(document.createTextNode('.'));
            div.appendChild(p);

            if (orderConfirmation.trackUrl) {
                const link = document.createElement('a');
                link.href = orderConfirmation.trackUrl;
                link.className = 'btn btn-outline-success btn-sm mt-2 w-100 fw-semibold';
                link.textContent = 'Track Order & Payment Status →';
                div.appendChild(link);
            }
        } else {
            div.textContent = message;
        }
        container.appendChild(div);
    },

    render() {
        const box = document.getElementById('cart-items');
        const sub = document.getElementById('cart-subtotal');
        const feeEl = document.getElementById('cart-service-fee');
        const totalEl = document.getElementById('cart-total');
        if (!box || !sub) return;

        box.textContent = '';
        if (!this.items.length) {
            box.textContent = 'No items added yet.';
            sub.textContent = '0 EGP';
            if (feeEl) feeEl.textContent = '0 EGP';
            if (totalEl) totalEl.textContent = '0 EGP';
            return;
        }

        let subtotal = 0;
        for (const i of this.items) {
            const lineTotal = i.price * i.quantity;
            subtotal += lineTotal;

            const row = document.createElement('div');
            row.className = 'd-flex justify-content-between align-items-center mb-2 gap-2';

            const left = document.createElement('span');
            left.className = 'text-dark';
            left.textContent = `${i.quantity}x ${i.name}`;

            const right = document.createElement('span');
            right.className = 'd-flex align-items-center gap-1 text-nowrap';

            const priceSpan = document.createElement('span');
            priceSpan.textContent = `${this.formatEgp(lineTotal)} EGP`;

            const decBtn = document.createElement('button');
            decBtn.type = 'button';
            decBtn.className = 'btn btn-outline-secondary btn-sm py-0 px-1';
            decBtn.textContent = '−';
            decBtn.title = 'Decrease quantity';
            decBtn.addEventListener('click', () => this.decrement(i.menuItemId));

            const incBtn = document.createElement('button');
            incBtn.type = 'button';
            incBtn.className = 'btn btn-outline-secondary btn-sm py-0 px-1';
            incBtn.textContent = '+';
            incBtn.title = 'Increase quantity';
            incBtn.addEventListener('click', () => this.add(i.menuItemId, i.name, i.price));

            const rmBtn = document.createElement('button');
            rmBtn.type = 'button';
            rmBtn.className = 'btn btn-link btn-sm text-danger p-0 ms-1 text-decoration-none';
            rmBtn.textContent = '×';
            rmBtn.title = 'Remove item';
            rmBtn.addEventListener('click', () => this.remove(i.menuItemId));

            right.append(priceSpan, decBtn, incBtn, rmBtn);
            row.append(left, right);
            box.appendChild(row);
        }

        const serviceFee = this.getServiceFee();
        const grandTotal = subtotal + serviceFee;

        sub.textContent = `${this.formatEgp(subtotal)} EGP`;
        if (feeEl) feeEl.textContent = `${this.formatEgp(serviceFee)} EGP`;
        if (totalEl) totalEl.textContent = `${this.formatEgp(grandTotal)} EGP`;
    },

    async submit(e, restaurantId) {
        e.preventDefault();
        if (this.isSubmitting) return;

        const feedback = document.getElementById('order-feedback');
        const submitBtn = document.getElementById('checkout-submit-btn');

        if (!this.items.length) {
            this.showAlert(feedback, 'warning', 'Please add at least one item first.');
            return;
        }

        const paymentMethod = document.getElementById('paymentMethod').value;
        const needsProof = paymentMethod === 'Digital Wallet' || paymentMethod === 'InstaPay';
        const proofInput = document.getElementById('paymentProofFile');
        const proofFile = proofInput?.files?.[0] || null;

        if (needsProof && !proofFile) {
            this.showAlert(feedback, 'warning', 'Please attach your transfer screenshot before submitting the order.');
            return;
        }

        const token = document.querySelector('#checkout-form input[name="__RequestVerificationToken"]')?.value;
        const formData = new FormData();
        formData.append('restaurantId', String(restaurantId));
        formData.append('memberId', document.getElementById('memberId').value.trim());
        formData.append('memberName', document.getElementById('memberName').value.trim());
        formData.append('phone', document.getElementById('phone').value.trim());
        formData.append('deliveryLocation', document.getElementById('deliveryLocation').value.trim());
        formData.append('paymentMethod', paymentMethod);
        formData.append('itemsJson', JSON.stringify(this.items.map(x => ({ menuItemId: x.menuItemId, quantity: x.quantity }))));
        if (proofFile) {
            formData.append('proofFile', proofFile);
        }

        this.isSubmitting = true;
        if (submitBtn) submitBtn.disabled = true;

        try {
            const res = await fetch('/api/orders', {
                method: 'POST',
                headers: { 'RequestVerificationToken': token || '' },
                body: formData
            });

            let data = null;
            const contentType = res.headers.get('content-type') || '';
            if (contentType.includes('application/json')) {
                data = await res.json();
            }

            if (res.ok && data) {
                this.items = [];
                this.render();
                document.getElementById('checkout-form')?.reset();
                this.onPaymentMethodChange();
                this.showAlert(feedback, 'success', '', data);
            } else {
                const errText = data?.error || (res.status === 400
                    ? 'Please check your order details and refresh if your session expired.'
                    : 'Unable to place order. Please try again.');
                this.showAlert(feedback, 'danger', errText);
            }
        } catch {
            this.showAlert(feedback, 'danger', 'Connection issue while placing your order. Please try again.');
        } finally {
            this.isSubmitting = false;
            if (submitBtn) submitBtn.disabled = false;
        }
    }
};

document.addEventListener('DOMContentLoaded', () => {
    gscCart.onPaymentMethodChange();
});
