// StockFlow Control Tower — Interactive, strict-CSP-compliant client logic.
// Powers: Obsidian mobile rail drawer, Dark/Light theme, Architecture Map dialog,
// Ctrl+K Command Palette (/api/products), SVG Health Donut hover, Chart Mode switcher,
// Table ↔ Card Grid switcher, Sortable tables, Quick Stock Move AJAX + Toasts,
// Live Transaction Preview, and Live Security Header Probe.

(function () {
  'use strict';

  const prefersReducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const srStatus = document.getElementById('sr-status');
  const toastRegion = document.getElementById('toast-region');

  function showToast(message, isError = false) {
    if (!toastRegion) return;
    const toast = document.createElement('div');
    toast.className = `toast-item${isError ? ' toast-error' : ''}`;
    toast.setAttribute('popover', 'manual');
    toast.setAttribute('role', isError ? 'alert' : 'status');

    const text = document.createElement('span');
    text.textContent = message;

    const closeBtn = document.createElement('button');
    closeBtn.type = 'button';
    closeBtn.className = 'toast-close';
    closeBtn.setAttribute('aria-label', 'Dismiss notification');
    closeBtn.textContent = '×';

    const removeToast = () => {
      if (typeof toast.hidePopover === 'function') {
        try { toast.hidePopover(); } catch (_) { /* ignore */ }
      }
      toast.remove();
    };

    closeBtn.addEventListener('click', removeToast);
    toast.append(text, closeBtn);
    toastRegion.appendChild(toast);

    if (typeof toast.showPopover === 'function') {
      try { toast.showPopover(); } catch (_) { /* ignore */ }
    }
    if (typeof document.ariaNotify === 'function') {
      try { document.ariaNotify(message); } catch (_) { /* ignore */ }
    } else if (srStatus) {
      srStatus.textContent = message;
    }

    const timer = setTimeout(() => {
      if (!toast.contains(document.activeElement)) removeToast();
    }, 4500);
    toast.addEventListener('focusin', () => clearTimeout(timer));
  }

  // 1. Dark / Light Theme Toggle
  const THEME_KEY = 'stockflow-theme';
  const savedTheme = localStorage.getItem(THEME_KEY);
  document.documentElement.setAttribute(
    'data-theme',
    savedTheme || (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')
  );

  document.querySelectorAll('[data-theme-toggle]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const next = document.documentElement.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
      document.documentElement.setAttribute('data-theme', next);
      localStorage.setItem(THEME_KEY, next);
    });
  });

  // 2. Mobile Command Rail Drawer
  const rail = document.getElementById('command-rail');
  const railBackdrop = document.querySelector('.rail-backdrop');
  function setRailOpen(open) {
    if (!rail) return;
    rail.classList.toggle('is-open', open);
    if (railBackdrop) railBackdrop.hidden = !open;
  }
  document.querySelectorAll('[data-open-rail]').forEach((b) => b.addEventListener('click', () => setRailOpen(true)));
  document.querySelectorAll('[data-close-rail]').forEach((b) => b.addEventListener('click', () => setRailOpen(false)));

  // 3. Architecture Map Dialog
  const archDialog = document.getElementById('arch-dialog');
  if (archDialog && typeof archDialog.showModal === 'function') {
    document.querySelectorAll('[data-open-arch]').forEach((btn) => {
      btn.addEventListener('click', () => {
        setRailOpen(false);
        archDialog.showModal();
      });
    });
  }

  // 4. Interactive SVG Health Donut Hover
  const donutMain = document.getElementById('donut-main');
  const donutSub = document.getElementById('donut-sub');
  if (donutMain && donutSub) {
    const defaultMain = donutMain.textContent;
    const defaultSub = donutSub.textContent;
    document.querySelectorAll('.donut-seg').forEach((seg) => {
      seg.addEventListener('pointerenter', () => {
        donutMain.textContent = seg.getAttribute('data-donut-val')?.split(' ')[0] || defaultMain;
        donutSub.textContent = seg.getAttribute('data-donut-label') || defaultSub;
      });
      seg.addEventListener('pointerleave', () => {
        donutMain.textContent = defaultMain;
        donutSub.textContent = defaultSub;
      });
    });
  }

  // 5. Animated KPI Count-up Numbers
  if (!prefersReducedMotion) {
    document.querySelectorAll('[data-countup]').forEach((el) => {
      const target = Number(el.getAttribute('data-countup'));
      const fmt = el.getAttribute('data-format');
      if (!Number.isFinite(target) || target === 0) return;

      const duration = 560;
      const start = performance.now();
      const formatVal = (v) =>
        fmt === 'currency'
          ? new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 0 }).format(Math.round(v))
          : new Intl.NumberFormat('en-US').format(Math.round(v));

      const tick = (now) => {
        const t = Math.min(1, (now - start) / duration);
        const eased = 1 - Math.pow(1 - t, 3);
        el.textContent = formatVal(target * eased);
        if (t < 1) requestAnimationFrame(tick);
      };
      requestAnimationFrame(tick);
    });
  }

  // 6. Interactive Monthly Stock Flow Chart (Hover Readout + Mode Toggle)
  const chart = document.getElementById('monthly-chart');
  const readout = document.getElementById('chart-readout');
  if (chart && readout) {
    chart.querySelectorAll('.chart-col').forEach((col) => {
      const show = () => {
        const month = col.getAttribute('data-month');
        const inQty = Number(col.getAttribute('data-in') || 0);
        const outQty = Number(col.getAttribute('data-out') || 0);
        const net = Number(col.getAttribute('data-net') || 0);
        const tx = Number(col.getAttribute('data-tx') || 0);
        readout.textContent = `${month}: +${inQty} received · -${outQty} dispatched · Net ${net >= 0 ? '+' : ''}${net} (${tx} txns)`;
      };
      col.addEventListener('pointerenter', show);
      col.addEventListener('focus', show);
      col.addEventListener('click', show);
    });

    document.querySelectorAll('[data-chart-mode]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const mode = btn.getAttribute('data-chart-mode');
        chart.setAttribute('data-mode', mode);
        document.querySelectorAll('[data-chart-mode]').forEach((b) => {
          const active = b === btn;
          b.classList.toggle('is-active', active);
          b.setAttribute('aria-pressed', String(active));
        });
        chart.querySelectorAll('.bar-mode-split').forEach((el) => { el.hidden = mode !== 'split'; });
        chart.querySelectorAll('.bar-mode-net').forEach((el) => { el.hidden = mode !== 'net'; });
        document.querySelectorAll('[data-legend-split]').forEach((el) => { el.hidden = mode !== 'split'; });
        document.querySelectorAll('[data-legend-net]').forEach((el) => { el.hidden = mode !== 'net'; });
      });
    });
  }

  // 7. Products Catalog: Table ↔ Card Grid View Switcher (persisted)
  const tableView = document.getElementById('catalog-table-view');
  const gridView = document.getElementById('catalog-grid-view');
  const viewButtons = document.querySelectorAll('[data-view-mode]');
  if (tableView && gridView && viewButtons.length > 0) {
    const VIEW_KEY = 'stockflow-catalog-view';
    function applyView(mode) {
      const isGrid = mode === 'grid';
      tableView.hidden = isGrid;
      gridView.hidden = !isGrid;
      viewButtons.forEach((b) => {
        const active = b.getAttribute('data-view-mode') === mode;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
    }
    applyView(localStorage.getItem(VIEW_KEY) || 'table');
    viewButtons.forEach((b) => {
      b.addEventListener('click', () => {
        const mode = b.getAttribute('data-view-mode') || 'table';
        localStorage.setItem(VIEW_KEY, mode);
        applyView(mode);
      });
    });
  }

  // 8. Sortable Data Tables
  const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: 'base' });
  document.querySelectorAll('.sortable-table').forEach((table) => {
    const tbody = table.tBodies[0];
    if (!tbody) return;

    function sortBy(button) {
      const th = button.closest('th');
      if (!th) return;
      const direction = th.getAttribute('aria-sort') === 'ascending' ? 'descending' : 'ascending';
      for (const h of table.tHead.rows[0].cells) h.removeAttribute('aria-sort');
      th.setAttribute('aria-sort', direction);

      const index = th.cellIndex;
      const type = th.dataset.type || 'text';
      const factor = direction === 'ascending' ? 1 : -1;
      const rows = [...tbody.rows];
      if (rows.length <= 1) return;

      const valueOf = (row) => row.cells[index]?.dataset.value ?? row.cells[index]?.textContent.trim() ?? '';
      rows.sort((a, b) => {
        const va = valueOf(a);
        const vb = valueOf(b);
        return factor * (type === 'number' ? Number(va) - Number(vb) : collator.compare(va, vb));
      });

      const applyOrder = () => {
        for (const row of rows) {
          if (typeof tbody.moveBefore === 'function') tbody.moveBefore(row, null);
          else tbody.appendChild(row);
        }
      };

      if (!prefersReducedMotion && typeof table.startViewTransition === 'function') {
        table.startViewTransition(applyOrder);
      } else {
        applyOrder();
      }
      if (srStatus) srStatus.textContent = `Sorted by ${button.textContent.trim()}, ${direction}, ${rows.length} rows`;
    }

    table.addEventListener('command', (e) => {
      if (e.command === '--sort') sortBy(e.source);
    });
    if (!('commandForElement' in HTMLButtonElement.prototype)) {
      table.tHead.querySelectorAll('button[command="--sort"]').forEach((b) => {
        b.addEventListener('click', () => sortBy(b));
      });
    }
  });

  // 9. Ctrl+K Command Palette with live /api/products search
  const cmdDialog = document.getElementById('command-palette');
  const cmdInput = document.getElementById('cmd-input');
  const cmdNavList = document.getElementById('cmd-nav-list');
  const cmdProdResults = document.getElementById('cmd-products-results');
  const cmdProdHeading = document.getElementById('cmd-products-heading');
  let searchTimer = null;

  function openCommandPalette() {
    if (!cmdDialog || typeof cmdDialog.showModal !== 'function') return;
    if (!cmdDialog.open) {
      cmdDialog.showModal();
      if (cmdInput) { cmdInput.value = ''; cmdInput.focus(); filterNav(''); }
      if (cmdProdResults) cmdProdResults.innerHTML = '';
      if (cmdProdHeading) cmdProdHeading.hidden = true;
    }
  }
  function filterNav(term) {
    if (!cmdNavList) return;
    const q = term.trim().toLowerCase();
    cmdNavList.querySelectorAll('li').forEach((li) => {
      li.hidden = q !== '' && !li.textContent.toLowerCase().includes(q);
    });
  }
  document.querySelectorAll('[data-open-command]').forEach((b) => b.addEventListener('click', openCommandPalette));
  document.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      openCommandPalette();
    }
  });
  if (cmdInput && cmdProdResults && cmdProdHeading) {
    cmdInput.addEventListener('input', () => {
      const q = cmdInput.value.trim();
      filterNav(q);
      clearTimeout(searchTimer);
      if (q.length < 2) { cmdProdResults.innerHTML = ''; cmdProdHeading.hidden = true; return; }
      searchTimer = setTimeout(async () => {
        try {
          const resp = await fetch(`/api/products?search=${encodeURIComponent(q)}&pageSize=6`);
          if (!resp.ok) return;
          const data = await resp.json();
          cmdProdResults.innerHTML = '';
          const items = data.items || [];
          cmdProdHeading.hidden = items.length === 0;
          items.forEach((p) => {
            const li = document.createElement('li');
            const a = document.createElement('a');
            a.href = `/Products/Details/${p.id}`;
            const left = document.createElement('span');
            left.textContent = `${p.name} (${p.sku})`;
            const right = document.createElement('span');
            right.className = 'muted mono';
            right.textContent = `${p.quantity} in stock`;
            a.append(left, right);
            li.appendChild(a);
            cmdProdResults.appendChild(li);
          });
        } catch (_) { /* ignore */ }
      }, 170);
    });
  }

  // 10. Instant Quick Stock Movement Modal (AJAX POST /api/transactions)
  const qsDialog = document.getElementById('quick-stock-dialog');
  const qsForm = document.getElementById('quick-stock-form');
  if (qsDialog && qsForm && typeof qsDialog.showModal === 'function') {
    const qsSubtitle = document.getElementById('qs-subtitle');
    const qsProductId = document.getElementById('qs-product-id');
    const qsCurrentQty = document.getElementById('qs-current-qty');
    const qsReorder = document.getElementById('qs-reorder');
    const qsQty = document.getElementById('qs-qty');
    const qsNotes = document.getElementById('qs-notes');
    const qsPreview = document.getElementById('qs-preview-text');
    const qsError = document.getElementById('qs-error');
    const qsSubmit = document.getElementById('qs-submit');

    function updateQsPreview() {
      const cur = Number(qsCurrentQty.value || 0);
      const qty = Number(qsQty.value || 0);
      const typeVal = Number(qsForm.querySelector('input[name="qsType"]:checked')?.value || 1);
      const after = typeVal === 1 ? cur + qty : cur - qty;
      qsPreview.textContent = `${cur} → ${after} units`;
      qsPreview.className = after < 0 ? 'text-danger' : (after <= Number(qsReorder.value || 0) ? '' : 'text-success');
      qsError.textContent = after < 0 ? `Insufficient stock: cannot subtract ${qty} from ${cur}.` : '';
      qsError.hidden = after >= 0;
      qsSubmit.disabled = after < 0 || qty <= 0;
    }

    document.querySelectorAll('[data-quick-move]').forEach((btn) => {
      btn.addEventListener('click', () => {
        qsProductId.value = btn.getAttribute('data-product-id') || '';
        qsCurrentQty.value = btn.getAttribute('data-product-qty') || '0';
        qsReorder.value = btn.getAttribute('data-product-reorder') || '0';
        qsSubtitle.textContent = `${btn.getAttribute('data-product-name')} (${btn.getAttribute('data-product-sku')})`;
        qsQty.value = '1';
        qsNotes.value = '';
        qsError.hidden = true;
        updateQsPreview();
        qsDialog.showModal();
        qsQty.focus();
      });
    });

    qsForm.querySelectorAll('input[name="qsType"]').forEach((r) => r.addEventListener('change', updateQsPreview));
    qsQty.addEventListener('input', updateQsPreview);
    document.querySelectorAll('[data-close-quick-stock]').forEach((b) => b.addEventListener('click', () => qsDialog.close()));

    qsForm.addEventListener('submit', async (e) => {
      e.preventDefault();
      qsSubmit.disabled = true;
      qsError.hidden = true;

      const productId = Number(qsProductId.value);
      const type = Number(qsForm.querySelector('input[name="qsType"]:checked')?.value || 1);
      const quantity = Number(qsQty.value);
      const notes = qsNotes.value.trim() || null;

      try {
        const resp = await fetch('/api/transactions', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ productId, type, quantity, notes })
        });
        const body = await resp.json().catch(() => ({}));
        if (!resp.ok) {
          qsError.textContent = body.detail || body.title || 'Transaction failed.';
          qsError.hidden = false;
          qsSubmit.disabled = false;
          return;
        }

        const reorder = Number(qsReorder.value || 0);
        const badgeCls = 'badge ' + (body.quantityAfter === 0 ? 'badge-out' : body.quantityAfter <= reorder ? 'badge-low' : 'badge-ok');
        const badgeTxt = body.quantityAfter === 0 ? 'Out of stock' : body.quantityAfter <= reorder ? 'Low stock' : 'In stock';

        // Update both table row and card grid in place
        document.querySelectorAll(`[data-product-row="${productId}"], [data-product-card="${productId}"]`).forEach((node) => {
          const qtyCell = node.querySelector('[data-qty-cell]');
          if (qtyCell) qtyCell.setAttribute('data-value', String(body.quantityAfter));
          node.querySelectorAll('[data-qty-value]').forEach((el) => { el.textContent = String(body.quantityAfter); });
          node.querySelectorAll('[data-quick-move]').forEach((b) => b.setAttribute('data-product-qty', String(body.quantityAfter)));
          node.querySelectorAll('[data-status-badge]').forEach((s) => { s.className = badgeCls; s.textContent = badgeTxt; });
          node.classList.remove('row-updated');
          void node.offsetWidth;
          node.classList.add('row-updated');
        });

        qsDialog.close();
        showToast(`${body.referenceNumber} committed: ${body.quantityBefore} → ${body.quantityAfter} units`);
      } catch (_) {
        qsError.textContent = 'Network error while committing transaction.';
        qsError.hidden = false;
      } finally {
        qsSubmit.disabled = false;
      }
    });
  }

  // 11. Live Security Header Probe on Admin -> SystemStatus
  const probeBtn = document.getElementById('btn-probe-headers');
  const probePanel = document.getElementById('probe-results-panel');
  const probeGrid = document.getElementById('probe-grid');
  const probeStatus = document.getElementById('probe-status');
  if (probeBtn && probePanel && probeGrid && probeStatus) {
    probeBtn.addEventListener('click', async () => {
      probeBtn.disabled = true;
      probeBtn.textContent = 'Probing middleware...';
      try {
        const resp = await fetch('/api/reports/summary', { cache: 'no-store' });
        probeStatus.textContent = `HTTP ${resp.status}`;
        probeStatus.className = `badge ${resp.ok ? 'badge-ok' : 'badge-out'}`;
        probeGrid.innerHTML = '';

        const headerNames = [
          'X-Correlation-ID',
          'X-Response-Time-Ms',
          'X-Content-Type-Options',
          'X-Frame-Options',
          'Referrer-Policy',
          'Permissions-Policy',
          'Content-Security-Policy'
        ];
        headerNames.forEach((name) => {
          const val = resp.headers.get(name) || '(not returned)';
          const card = document.createElement('div');
          card.className = 'probe-item';
          const label = document.createElement('small');
          label.textContent = name;
          const code = document.createElement('code');
          code.textContent = name === 'X-Response-Time-Ms' ? `${val} ms` : val;
          card.append(label, code);
          probeGrid.appendChild(card);
        });
        probePanel.hidden = false;
        showToast('Live middleware headers verified!');
      } catch (_) {
        showToast('Failed to probe /api/reports/summary', true);
      } finally {
        probeBtn.disabled = false;
        probeBtn.textContent = 'Run Live Security Header Probe';
      }
    });
  }

  // 12. Live Stock Movement Preview on /Transactions/Create
  const txForm = document.getElementById('tx-create-form');
  if (txForm) {
    const productSel = document.getElementById('ProductId');
    const qtyInput = document.getElementById('Quantity');
    const txName = document.getElementById('txp-name');
    const txBefore = document.getElementById('txp-before');
    const txDelta = document.getElementById('txp-delta');
    const txAfter = document.getElementById('txp-after');
    const txWarn = document.getElementById('txp-warning');

    function updateTxPreview() {
      const opt = productSel?.selectedOptions?.[0];
      if (!opt || !opt.value) {
        txName.textContent = 'Select a product to preview the stock balance change.';
        txBefore.textContent = '—'; txDelta.textContent = '—'; txAfter.textContent = '—';
        txWarn.hidden = true;
        return;
      }
      const match = opt.textContent.match(/\(Qty:\s*(\d+)\)/);
      const current = match ? Number(match[1]) : 0;
      const qty = Math.max(0, Number(qtyInput?.value || 0));
      const type = txForm.querySelector('input[name="Type"]:checked')?.value || 'StockIn';
      const isPosAdj = txForm.querySelector('input[name="IsPositiveAdjustment"]:checked')?.value !== 'false';
      const delta = type === 'StockIn' ? qty : type === 'StockOut' ? -qty : (isPosAdj ? qty : -qty);
      const after = current + delta;

      txName.textContent = opt.textContent.replace(/\s*\(Qty:.*?\)\s*$/, '');
      txBefore.textContent = String(current);
      txDelta.textContent = `${delta >= 0 ? '+' : ''}${delta}`;
      txDelta.className = `kpi-value ${delta >= 0 ? 'text-success' : 'text-danger'}`;
      txAfter.textContent = String(after);
      txAfter.className = `kpi-value ${after < 0 ? 'text-danger' : ''}`;
      txWarn.textContent = after < 0 ? `This movement would result in negative stock (${after}). The ADO.NET transaction will reject it.` : '';
      txWarn.hidden = after >= 0;
    }

    productSel?.addEventListener('change', updateTxPreview);
    qtyInput?.addEventListener('input', updateTxPreview);
    txForm.querySelectorAll('input[name="Type"], input[name="IsPositiveAdjustment"]').forEach((r) => r.addEventListener('change', updateTxPreview));
    updateTxPreview();
  }

  // 13. Login Role Tile Quick-Fill with Selected State
  document.querySelectorAll('[data-demo-email]').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.role-tile').forEach((t) => t.classList.remove('is-picked'));
      btn.classList.add('is-picked');
      const email = document.getElementById('Email');
      const password = document.getElementById('Password');
      if (email && password) {
        email.value = btn.getAttribute('data-demo-email') || '';
        password.value = btn.getAttribute('data-demo-pass') || '';
      }
    });
  });

  // 14. Utilities: alerts, password toggle, dialog light-dismiss fallback, delete confirm, adjust toggle
  document.querySelectorAll('[data-dismiss-alert]').forEach((b) => {
    b.addEventListener('click', () => b.closest('.alert')?.remove());
  });
  document.querySelectorAll('[data-toggle-password]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const input = document.getElementById(btn.getAttribute('data-toggle-password'));
      if (!input) return;
      const show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      btn.setAttribute('aria-pressed', String(show));
      btn.textContent = show ? 'Hide' : 'Show';
    });
  });
  if (typeof HTMLDialogElement !== 'undefined' && !('closedBy' in HTMLDialogElement.prototype)) {
    const isOutside = (e, d) => {
      const r = d.getBoundingClientRect();
      return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
    };
    document.querySelectorAll('dialog[closedby="any"]').forEach((dialog) => {
      let down = false;
      dialog.addEventListener('pointerdown', (e) => { down = isOutside(e, dialog); });
      dialog.addEventListener('pointerup', (e) => { if (down && isOutside(e, dialog)) dialog.close(); });
    });
  }
  const confirmDialog = document.getElementById('confirm-delete-dialog');
  if (confirmDialog && typeof confirmDialog.showModal === 'function') {
    const form = document.getElementById('confirm-delete-form');
    const messageEl = document.getElementById('confirm-delete-message');
    const titleEl = document.getElementById('confirm-delete-title');
    document.querySelectorAll('[data-confirm-action]').forEach((btn) => {
      btn.addEventListener('click', () => {
        if (form) form.setAttribute('action', btn.getAttribute('data-confirm-action') || '');
        if (titleEl) titleEl.textContent = btn.getAttribute('data-confirm-title') || 'Confirm action';
        if (messageEl) messageEl.textContent = btn.getAttribute('data-confirm-message') || 'Are you sure?';
        confirmDialog.showModal();
      });
    });
    confirmDialog.addEventListener('close', () => { confirmDialog.returnValue = ''; });
  }
  const txTypeInputs = document.querySelectorAll('input[name="Type"]');
  const adjustWrap = document.getElementById('adjustment-direction-wrap');
  if (txTypeInputs.length > 0 && adjustWrap) {
    const syncAdj = () => {
      const selected = document.querySelector('input[name="Type"]:checked');
      adjustWrap.hidden = !(selected && selected.value === 'Adjustment');
    };
    txTypeInputs.forEach((r) => r.addEventListener('change', syncAdj));
    syncAdj();
  }
})();
