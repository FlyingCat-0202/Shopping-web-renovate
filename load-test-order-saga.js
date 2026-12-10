import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

export const options = {
  stages: [
    { duration: '10s', target: 10 },
    { duration: '25s', target: 30 },
    { duration: '25s', target: 60 },
    { duration: '10s', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.05'],
    http_req_duration: ['p(95)<1000'],
  },
};

const USER_URL = __ENV.USER_URL || 'https://localhost:54523';
const PRODUCT_URL = __ENV.PRODUCT_URL || 'https://localhost:7014';
const CART_URL = __ENV.CART_URL || 'https://localhost:63710';
const ORDER_URL = __ENV.ORDER_URL || 'https://localhost:7070';

const err400 = new Counter('http_errors_400');
const err409 = new Counter('http_errors_409');
const err500 = new Counter('http_errors_500');
const err504 = new Counter('http_errors_504');
const errOther = new Counter('http_errors_other');

let vuToken = null;

function recordError(step, res) {
  if (res.status === 400) err400.add(1);
  else if (res.status === 409) err409.add(1);
  else if (res.status === 500) err500.add(1);
  else if (res.status === 504 || res.status === 0) err504.add(1);
  else errOther.add(1);

  if (__VU <= 3) {
    console.error(`${step} FAIL status=${res.status} body=${res.body}`);
  }
}

export function setup() {
  // Fetch 10 pages (~100 products) to spread load across many product rows and avoid artificial hot-row lock contention
  const products = [];
  for (let page = 1; page <= 10; page++) {
    const prodRes = http.get(`${PRODUCT_URL}/api/product?pageNumber=${page}`);
    if (prodRes.status === 200) {
      const body = prodRes.json();
      for (const p of body.items || body.Items || []) {
        products.push({
          id: p.id || p.Id,
          name: p.name || p.Name,
          price: p.price || p.Price,
        });
      }
    }
  }

  if (products.length === 0) {
    throw new Error('Setup failed: no seeded products found.');
  }

  return { products };
}

function ensureVuToken() {
  if (vuToken) return vuToken;

  const unique = `bench_${__VU}_${Date.now()}`;
  const email = `${unique}@shop.com`;
  const password = 'Password123!';
  const jsonHeaders = { headers: { 'Content-Type': 'application/json' } };

  const regRes = http.post(
    `${USER_URL}/api/user`,
    JSON.stringify({ username: unique, password, email }),
    jsonHeaders
  );
  check(regRes, { 'user registered': (r) => r.status === 201 });

  const loginRes = http.post(
    `${USER_URL}/api/user/login`,
    JSON.stringify({ email, password }),
    jsonHeaders
  );
  check(loginRes, { 'login succeeded': (r) => r.status === 200 });

  vuToken = loginRes.json('accessToken') || loginRes.json('AccessToken');
  return vuToken;
}

export default function (data) {
  const token = ensureVuToken();
  const headers = {
    'Content-Type': 'application/json',
    Authorization: `Bearer ${token}`,
  };

  const product = data.products[Math.floor(Math.random() * data.products.length)];

  const cartRes = http.post(
    `${CART_URL}/api/cart/items`,
    JSON.stringify({
      productId: product.id,
      productName: product.name,
      unitPrice: product.price,
      quantity: 1,
    }),
    { headers }
  );
  const cartOk = check(cartRes, { 'cart updated': (r) => r.status === 200 });
  if (!cartOk) {
    recordError('CART', cartRes);
    return;
  }

  const orderRes = http.post(
    `${ORDER_URL}/api/order`,
    JSON.stringify({ paymentMethod: 1, selectedProductIds: [product.id] }), // 1 = COD
    { headers }
  );
  const orderOk = check(orderRes, { 'order created (201)': (r) => r.status === 201 });
  if (!orderOk) {
    recordError('ORDER', orderRes);
  }

  sleep(0.2);
}
