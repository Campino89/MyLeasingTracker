const ALLOWED_ORIGIN = "https://campino89.github.io";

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

        if (url.pathname === "/health" && request.method === "GET") {
            return Response.json({
                status: "healthy",
                service: "MyLeasingTracker API",
                version: "1.1.0",
                timestamp: new Date().toISOString()
            }, {
                headers: corsHeaders
            });
        }

        return Response.json({
            error: "Not Found"
        }, {
            status: 404,
            headers: corsHeaders
        });
    }
};
