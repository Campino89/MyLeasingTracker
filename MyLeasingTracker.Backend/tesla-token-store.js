import { DurableObject } from "cloudflare:workers";

export class TeslaTokenStore extends DurableObject {
    constructor(ctx, env) {
        super(ctx, env);

        this.storage = ctx.storage;
    }

    async health() {
        return {
            status: "healthy",
            storage: "durable-object",
            backend: "sqlite"
        };
    }

    async consumeState(nonce, expiresAt) {
        const now = Math.floor(Date.now() / 1000);

        if (
            !/^[a-f0-9]{64}$/.test(nonce) ||
            !Number.isInteger(expiresAt) ||
            expiresAt <= now ||
            expiresAt > now + 600
        ) {
            return false;
        }

        return this.storage.transaction(async tx => {
            const key = `oauth-state:${nonce}`;

            if (await tx.get(key)) {
                return false;
            }

            await tx.put(key, expiresAt);

            return true;
        });
    }
}
