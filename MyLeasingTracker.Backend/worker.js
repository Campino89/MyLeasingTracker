export { TeslaTokenStore } from "./tesla-token-store.js";

const ALLOWED_ORIGIN = "https://campino89.github.io";

const TESLA_AUTHORIZE_URL =
    "https://auth.tesla.com/oauth2/v3/authorize";

const TESLA_REDIRECT_URI =
    "https://myleasingtracker-api.campino1989.workers.dev/auth/callback/";

const TESLA_SCOPES =
    "openid vehicle_device_data offline_access";

const STATE_COOKIE = "__Host-tesla_oauth_state";
const STATE_TTL = 600;

async function signState(state, secret) {
    const encoder = new TextEncoder();

    const key = await crypto.subtle.importKey(
        "raw",
        encoder.encode(secret),
        { name: "HMAC", hash: "SHA-256" },
        false,
        ["sign"]
    );

    const signature = await crypto.subtle.sign(
        "HMAC",
        key,
        encoder.encode(state)
    );

    return Array.from(new Uint8Array(signature))
        .map(b => b.toString(16).padStart(2, "0"))
        .join("");
}

async function createState(secret) {
    const bytes = crypto.getRandomValues(
        new Uint8Array(32)
    );

    const nonce = Array.from(bytes)
        .map(b => b.toString(16).padStart(2, "0"))
        .join("");

    const expiresAt =
        Math.floor(Date.now() / 1000) + STATE_TTL;

    const payload = `${nonce}.${expiresAt}`;
    const signature = await signState(payload, secret);

    return `${payload}.${signature}`;
}

async function handleLogin(env) {
    if (!env.TESLA_CLIENT_ID || !env.OAUTH_STATE_SECRET) {
        return Response.json({
            error: "OAuth configuration incomplete"
        }, {
            status: 500,
            headers: { "Cache-Control": "no-store" }
        });
    }

    const state = await createState(
        env.OAUTH_STATE_SECRET
    );

    const authorizeUrl = new URL(TESLA_AUTHORIZE_URL);

    authorizeUrl.searchParams.set(
        "client_id", env.TESLA_CLIENT_ID
    );

    authorizeUrl.searchParams.set(
        "redirect_uri", TESLA_REDIRECT_URI
    );

    authorizeUrl.searchParams.set(
        "response_type", "code"
    );

    authorizeUrl.searchParams.set(
        "scope", TESLA_SCOPES
    );

    authorizeUrl.searchParams.set(
        "state", state
    );

    authorizeUrl.searchParams.set(
        "prompt", "login"
    );

    return new Response(null, {
        status: 302,
        headers: {
            "Location": authorizeUrl.toString(),
            "Set-Cookie":
                `${STATE_COOKIE}=${state}; ` +
                `Max-Age=${STATE_TTL}; ` +
                "Path=/; HttpOnly; Secure; SameSite=Lax",
            "Cache-Control": "no-store",
            "Referrer-Policy": "no-referrer"
        }
    });
}

async function validateState(state, secret) {
    if (!state || !secret || state.length > 200) {
        return false;
    }

    const match = state.match(
        /^([a-f0-9]{64})\.(\d{10})\.([a-f0-9]{64})$/
    );

    if (!match) {
        return false;
    }

    const [, nonce, expiry, signature] = match;
    const now = Math.floor(Date.now() / 1000);
    const expiresAt = Number(expiry);

    if (expiresAt <= now || expiresAt > now + STATE_TTL) {
        return false;
    }

    const encoder = new TextEncoder();

    const key = await crypto.subtle.importKey(
        "raw",
        encoder.encode(secret),
        { name: "HMAC", hash: "SHA-256" },
        false,
        ["verify"]
    );

    const signatureBytes = Uint8Array.from(
        signature.match(/.{2}/g),
        hex => parseInt(hex, 16)
    );

    return crypto.subtle.verify(
        "HMAC",
        key,
        signatureBytes,
        encoder.encode(`${nonce}.${expiry}`)
    );
}

function getCookie(request, name) {
    const cookies = request.headers.get("Cookie") || "";

    for (const cookie of cookies.split(";")) {
        const value = cookie.trim();

        if (value.startsWith(`${name}=`)) {
            return value.slice(name.length + 1);
        }
    }

    return null;
}

function callbackResponse(body, status) {
    return Response.json(body, {
        status,
        headers: {
            "Cache-Control": "no-store",
            "Referrer-Policy": "no-referrer",
            "Set-Cookie":
                `${STATE_COOKIE}=; Max-Age=0; ` +
                "Path=/; HttpOnly; Secure; SameSite=Lax"
        }
    });
}

async function handleCallback(request, env) {
    const url = new URL(request.url);

    const state = url.searchParams.get("state");
    const code = url.searchParams.get("code");
    const error = url.searchParams.get("error");

    const cookieState = getCookie(
        request, STATE_COOKIE
    );

    if (!state || !cookieState || state !== cookieState) {
        return callbackResponse({
            error: "Invalid OAuth state"
        }, 400);
    }

    if (!await validateState(state, env.OAUTH_STATE_SECRET)) {
        return callbackResponse({
            error: "Invalid or expired OAuth state"
        }, 400);
    }

    if (error) {
        return callbackResponse({
            error: "Tesla authorization failed"
        }, 400);
    }

    const [nonce, expiry] = state.split(".");

    const store = env.TESLA_TOKEN_STORE.getByName(
        "oauth-replay-protection"
    );

    let stateConsumed;

    try {
        stateConsumed = await store.consumeState(
            nonce,
            Number(expiry)
        );
    } catch {
        return callbackResponse({
            error: "OAuth state storage unavailable"
        }, 503);
    }

    if (!stateConsumed) {
        return callbackResponse({
            error: "OAuth state already used or expired"
        }, 400);
    }

    if (!code) {
        return callbackResponse({
            error: "Authorization code missing"
        }, 400);
    }

    return callbackResponse({
        status: "success",
        message: "Tesla OAuth callback validated",
        stateValidated: true,
        replayProtected: true,
        authorizationCodeReceived: true,
        tokenExchangeImplemented: false
    }, 200);
}

export default {
    async fetch(request, env, ctx) {
        const url = new URL(request.url);
        const origin = request.headers.get("Origin");

        const corsHeaders = {
            "Access-Control-Allow-Origin": ALLOWED_ORIGIN,
            "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
            "Access-Control-Allow-Headers": "Content-Type, Authorization",
            "Access-Control-Max-Age": "86400",
            "Vary": "Origin"
        };

        if (origin && origin !== ALLOWED_ORIGIN) {
            return Response.json({
                error: "Forbidden origin"
            }, {
                status: 403
            });
        }

        if (request.method === "OPTIONS") {
            return new Response(null, {
                status: 204,
                headers: corsHeaders
            });
        }

        if (url.pathname === "/health" &&
            request.method === "GET") {

            return Response.json({
                status: "healthy",
                service: "MyLeasingTracker API",
                version: "1.4.0",
                timestamp: new Date().toISOString()
            }, {
                headers: corsHeaders
            });
        }

        if (url.pathname === "/auth/login" &&
            request.method === "GET") {

            return handleLogin(env);
        }

        if (url.pathname === "/auth/callback/" &&
            request.method === "GET") {

            return handleCallback(request, env);
        }

        return Response.json({
            error: "Not Found"
        }, {
            status: 404,
            headers: corsHeaders
        });
    }
};



