// Данные из базы показываем на странице как текст.
function escapeHtml(value) {
    const span = document.createElement('span');
    span.textContent = value;
    return span.innerHTML;
}

let currentRole = '';
let products = [];

function showMessage(text) {
    document.getElementById('messageBox').textContent = text || '';
}

function switchScreen(screenId, messageText) {
    let screens = ['loginScreen', 'catalogScreen', 'productFormScreen', 'addCartScreen', 'cartScreen', 'ordersScreen'];
    for (let i = 0; i < screens.length; i++) {
        document.getElementById(screens[i]).style.display = 'none';
    }
    document.getElementById(screenId).style.display = 'block';
    showMessage(messageText);
}

async function sendToServer(url, data) {
    let options = {};
    if (data !== undefined) {
        options = {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(data)
        };
    }

    let response;
    try {
        response = await fetch('/' + url, options);
    } catch {
        showMessage('Нет связи с сервером');
        return null;
    }

    if (response.status === 401) {
        document.getElementById('nav').style.display = 'none';
        switchScreen('loginScreen', 'Войдите в систему');
        return null;
    }

    if (!response.ok) {
        let errorText = await response.json().catch(() => 'Проверьте введённые данные');
        showMessage(response.status === 403 ? 'Недостаточно прав' : errorText);
        return null;
    }

    return await response.json();
}

async function login() {
    let name = document.getElementById('loginInput').value.trim();
    let password = document.getElementById('passwordInput').value;

    let role = await sendToServer('login', { name: name, password: password });
    if (role === null) return;

    document.getElementById('passwordInput').value = '';
    showMenu(role);
}

function showMenu(role) {
    currentRole = role;
    document.getElementById('roleLabel').textContent = currentRole;
    document.getElementById('nav').style.display = 'flex';

    document.getElementById('btnAddProd').style.display = (role === 'Администратор') ? 'inline-block' : 'none';
    document.getElementById('btnCart').style.display = (role === 'Клиент') ? 'inline-block' : 'none';
    document.getElementById('btnOrders').style.display = (role !== 'Клиент') ? 'inline-block' : 'none';

    openCatalog();
}

async function logout() {
    if (!await sendToServer('logout', {})) return;
    currentRole = '';
    document.getElementById('nav').style.display = 'none';
    switchScreen('loginScreen');
}


function openCatalog(messageText) {
    switchScreen('catalogScreen', messageText);
    loadProducts(true);
}

async function loadProducts(keepMessage = false) {
    if (!keepMessage) showMessage('');
    let q = document.getElementById('searchInput').value;
    let min = document.getElementById('minPriceInput').value;
    let max = document.getElementById('maxPriceInput').value;
    let desc = document.getElementById('sortSelect').value;

    if (min !== '' && max !== '' && Number(min) > Number(max)) {
        showMessage('Проверьте диапазон цен');
        return;
    }
    let url = 'products?q=' + encodeURIComponent(q) + '&desc=' + desc;
    if (min !== '') url += '&min=' + min;
    if (max !== '') url += '&max=' + max;

    let list = await sendToServer(url);
    if (list === null) return;

    products = list;
    let grid = document.getElementById('productsGrid');

    if (products.length === 0) {
        grid.innerHTML = '<p>Ничего не найдено.</p>';
        return;
    }

    let html = '';
    for (let i = 0; i < products.length; i++) {
        let p = products[i];
        let btn = '';

        if (currentRole === 'Администратор') {
            btn = '<button class="light" onclick="openProductForm(' + i + ')">Изменить</button>';
        } else if (currentRole === 'Клиент') {
            btn = '<button onclick="openAddCart(' + i + ')">В корзину</button>';
        }

        if (p.stock === 0 && currentRole === 'Клиент') btn = '<span>Раскупили</span>';
        html += '<article>';
        html += '<small>' + escapeHtml(p.category) + ' · ' + p.stock + ' шт.</small>';
        html += '<h2>' + escapeHtml(p.title) + '</h2>';
        html += '<div class="line"><b>' + p.price + ' ₽</b>' + btn + '</div>';
        html += '</article>';
    }
    grid.innerHTML = html;
}


// Сверяем исходный остаток при сохранении, чтобы не отменить продажу.
let originalStock = null;
function openProductForm(index) {
    if (index === undefined) {
        document.getElementById('formHeading').textContent = 'Добавление нового товара';
        document.getElementById('prodId').value = 0;
        document.getElementById('prodTitle').value = '';
        document.getElementById('prodCategory').value = 'Хлеб';
        document.getElementById('prodPrice').value = '';
    } else {
        let p = products[index];
        document.getElementById('formHeading').textContent = 'Изменение товара';
        document.getElementById('prodId').value = p.id;
        document.getElementById('prodTitle').value = p.title;
        document.getElementById('prodCategory').value = p.category;
        document.getElementById('prodPrice').value = p.price;
    }
    originalStock = index === undefined ? null : products[index].stock;
    document.getElementById('prodStock').value = originalStock ?? 20;
    switchScreen('productFormScreen');
}

async function saveProduct() {
    let id = Number(document.getElementById('prodId').value);
    let title = document.getElementById('prodTitle').value.trim();
    let category = document.getElementById('prodCategory').value;
    let price = Number(document.getElementById('prodPrice').value);

    const stock = document.getElementById('prodStock').valueAsNumber;
    if (!Number.isInteger(stock) || stock < 0 || stock > 2147483647) {
        showMessage('Введите целое количество от 0 до 2147483647');
        return;
    }
    if (title === '' || price <= 0) {
        showMessage('Укажите название и положительную цену');
        return;
    }

    if (!confirm('Сохранить товар «' + title + '» за ' + price + ' ₽, на складе ' + stock + ' шт.?')) return;

    let answer = await sendToServer('product', { id: id, title: title, category: category, price: price, stock, originalStock });
    if (answer !== null) {
        openCatalog(answer);
    }
}


let unitPrice = 0;
function changeQty(delta) {
    const field = document.getElementById('qtyInput');
    field.value = Math.max(1, Math.min(Number(field.max), Math.trunc(Number(field.value)) + delta));
    showSubtotal();
}

function showSubtotal() {
    const field = document.getElementById('qtyInput');
    const qty = Number(field.value);
    const total = Math.round(unitPrice * 100) * qty / 100;
    document.getElementById('subtotal').textContent =
        Number.isInteger(qty) && qty >= 1 && qty <= Number(field.max)
        ? 'Сумма за выбранное количество — ' + total + ' ₽'
        : 'Выберите от 1 до ' + field.max + ' шт.';
}

async function openAddCart(index) {
    let p = products[index];
    const cart = await sendToServer('cart');
    if (!cart) return;
    const inCart = cart.find(item => item.id === p.id)?.qty ?? 0;
    const available = Math.min(20, p.stock) - inCart;
    if (available < 1) {
        showMessage('В корзине уже максимальное количество этого товара');
        return;
    }
    unitPrice = cart.find(item => item.id === p.id)?.price ?? p.price;
    document.getElementById('qtyInput').max = available;
    document.getElementById('qtyHint').textContent = 'Можно добавить до ' + available + ' шт.';
    document.getElementById('addTitle').textContent = p.title;
    document.getElementById('addPrice').textContent = unitPrice + ' ₽';
    document.getElementById('addProdId').value = p.id;
    document.getElementById('qtyInput').value = 1;
    showSubtotal();
    switchScreen('addCartScreen');
}

async function addToCart() {
    let id = Number(document.getElementById('addProdId').value);
    let qty = Number(document.getElementById('qtyInput').value);

    if (!Number.isInteger(qty) || qty < 1 || qty > Number(document.getElementById('qtyInput').max)) {
        showMessage('Проверьте количество штук');
        return;
    }

    let answer = await sendToServer('cart', { id: id, qty: qty });
    if (answer !== null) {
        openCart();
    }
}

async function removeFromCart(productId) {
    if (!await sendToServer('cart', { id: productId, qty: 0 })) return;
    openCart();
}

async function openCart() {
    let items = await sendToServer('cart');
    if (items === null) return;

    switchScreen('cartScreen');
    let listBox = document.getElementById('cartList');
    let footerBox = document.getElementById('cartFooter');

    if (items.length === 0) {
        listBox.innerHTML = '<p>Корзина пуста. Выберите выпечку на витрине.</p>';
        footerBox.style.display = 'none';
        return;
    }

    footerBox.style.display = 'block';
    let total = 0;
    let html = '';

    for (let i = 0; i < items.length; i++) {
        let item = items[i];
        total += Math.round(item.price * 100) * item.qty;
        html += '<article class="line">';
        html += '<span><b>' + escapeHtml(item.title) + '</b> (' + item.qty + ' шт. × ' + item.price + ' ₽)</span>';
        html += '<button class="light" onclick="removeFromCart(' + item.id + ')">Убрать</button>';
        html += '</article>';
    }

    listBox.innerHTML = html;
    document.getElementById('cartTotal').textContent = total / 100;
}

async function checkout() {
    let time = document.getElementById('pickupInput').value;
    let total = document.getElementById('cartTotal').textContent;

    if (time === '') {
        showMessage('Выберите время самовывоза');
        return;
    }

    if (!confirm('Оформить заказ на сумму ' + total + ' ₽?')) return;

    let order = await sendToServer('checkout', { id: 0, time: time });
    if (order !== null) {
        let dateText = new Date(time).toLocaleString('ru-RU');
        openCatalog('Заказ №' + order.id + ' оформлен! Сумма: ' + order.total + ' ₽. Самовывоз: ' + dateText);
    }
}

async function openOrders(messageText) {
    let orders = await sendToServer('orders');
    if (orders === null) return;

    switchScreen('ordersScreen', messageText);
    let listBox = document.getElementById('ordersList');

    if (orders.length === 0) {
        listBox.innerHTML = '<p>Заказов пока нет.</p>';
        return;
    }

    let html = '';
    for (let i = 0; i < orders.length; i++) {
        let o = orders[i];
        let dateText = new Date(o.pickup).toLocaleString('ru-RU');

        let btnText = '';
        if (o.state === 1) btnText = 'Взять в работу';
        if (o.state === 2) btnText = 'Готов к выдаче';
        if (o.state === 3) btnText = 'Выдать клиенту';

        let statusBtn = (o.state < 4)
            ? '<button onclick="changeStatus(' + o.id + ', ' + (o.state + 1) + ')">' + btnText + '</button>'
            : '<b>Заказ выдан</b>';

        let timeBlock = '<span>Выдача: ' + dateText + '</span>';
        if (currentRole === 'Администратор' && o.state < 4) {
            timeBlock = '<div class="line">' +
                '<input type="datetime-local" id="time_' + o.id + '" value="' + o.pickup + '">' +
                '<button class="light" onclick="movePickup(' + o.id + ')">Перенести</button>' +
                '</div>';
        }

        html += '<article>';
        html += '<div class="line"><b>Заказ №' + o.id + ' · ' + escapeHtml(o.customer) + '</b><small>' + escapeHtml(o.label) + '</small></div>';
        html += '<p>Состав: ' + escapeHtml(o.items) + ' — ' + o.total + ' ₽</p>';
        html += '<div class="line">' + timeBlock + statusBtn + '</div>';
        html += '</article>';
    }
    listBox.innerHTML = html;
}
async function changeStatus(orderId, nextState) {
    if (!confirm('Изменить статус заказа №' + orderId + '?')) return;
    let answer = await sendToServer('status', { id: orderId, state: nextState });
    if (answer !== null) {
        openOrders(answer);
    }
}
async function movePickup(orderId) {
    let newTime = document.getElementById('time_' + orderId).value;
    if (!newTime) return showMessage('Укажите новое время');
    if (!confirm('Перенести выдачу заказа №' + orderId + '?')) return;
    let answer = await sendToServer('move', { id: orderId, time: newTime });
    if (answer !== null) {
        openOrders(answer);
    }
}

// При обновлении страницы восстанавливаем меню по роли из cookie.
async function restoreLogin() {
    try {
        const response = await fetch('/me');
        if (response.ok) showMenu(await response.json());
    } catch {
        showMessage('Нет связи с сервером');
    }
}
restoreLogin();
