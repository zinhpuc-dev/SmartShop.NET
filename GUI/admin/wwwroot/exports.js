(() => {
    const escapeHtml = value => String(value ?? "").replace(/[&<>"']/g, char => ({
        "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
    })[char]);
    const money = value => new Intl.NumberFormat("vi-VN", { style: "currency", currency: "VND", maximumFractionDigits: 0 }).format(value ?? 0);

    window.smartShopExports = {
        download(filename, base64, mimeType) {
            const binary = atob(base64);
            const bytes = new Uint8Array(binary.length);
            for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
            const url = URL.createObjectURL(new Blob([bytes], { type: mimeType }));
            const link = document.createElement("a");
            link.href = url;
            link.download = filename;
            document.body.appendChild(link);
            link.click();
            link.remove();
            setTimeout(() => URL.revokeObjectURL(url), 1000);
        },

        printInvoice(invoice) {
            const printWindow = window.open("", "_blank", "width=900,height=700");
            if (!printWindow) throw new Error("Trình duyệt đã chặn cửa sổ in.");
            const lines = (invoice.lines ?? []).map(line => `<tr>
                <td>${escapeHtml(line.productCode)}</td><td>${escapeHtml(line.productName)}</td>
                <td class="number">${line.quantity ?? 0}</td><td class="number">${money(line.actualUnitPrice ?? line.unitPrice)}</td>
                <td class="number">${money(line.lineTotal)}</td></tr>`).join("");
            const date = invoice.created ? new Date(invoice.created).toLocaleString("vi-VN") : "";
            printWindow.document.open();
            printWindow.document.write(`<!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Hóa đơn ${escapeHtml(invoice.code)}</title>
                <style>body{font:14px Arial,sans-serif;color:#172033;margin:40px}h1{text-align:center;font-size:24px;margin-bottom:4px}.subtitle{text-align:center;color:#647187;margin:0 0 28px}.meta{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin-bottom:24px}.meta div{padding:8px 0;border-bottom:1px solid #dce2eb}table{width:100%;border-collapse:collapse}th,td{padding:10px 8px;border:1px solid #cbd3df;text-align:left}th{background:#f1f4f8}.number{text-align:right;white-space:nowrap}.total{text-align:right;font-size:18px;font-weight:bold;margin:22px 4px}.thanks{text-align:center;color:#647187;margin-top:40px}@media print{body{margin:15mm}}</style></head><body>
                <h1>HÓA ĐƠN BÁN HÀNG</h1><p class="subtitle">SMARTSHOP</p>
                <div class="meta"><div><b>Mã hóa đơn:</b> ${escapeHtml(invoice.code)}</div><div><b>Ngày lập:</b> ${escapeHtml(date)}</div>
                <div><b>Mã đơn hàng:</b> ${escapeHtml(invoice.orderCode)}</div><div><b>Nhân viên:</b> ${escapeHtml(invoice.employeeName)} (${escapeHtml(invoice.employeeCode)})</div>
                <div><b>Thanh toán:</b> ${escapeHtml(invoice.paymentMethod)}</div><div><b>Trạng thái:</b> ${escapeHtml(invoice.status)}</div></div>
                <table><thead><tr><th>Mã SP</th><th>Sản phẩm</th><th class="number">SL</th><th class="number">Đơn giá</th><th class="number">Thành tiền</th></tr></thead><tbody>${lines}</tbody></table>
                <p class="total">Tổng thanh toán: ${money(invoice.total)}</p><p class="thanks">Cảm ơn quý khách đã mua hàng!</p>
                <script>window.addEventListener('load',()=>setTimeout(()=>window.print(),250));<\/script></body></html>`);
            printWindow.document.close();
        }
    };
})();
