from Crypto.PublicKey import RSA
from Crypto.Cipher import PKCS1_OAEP
from Crypto.Signature import pkcs1_15
from Crypto.Hash import SHA256
import base64

# ─────────────────────────────────────────
# 1. KEY GENERATION
# ─────────────────────────────────────────

def generate_keys(bits=2048):
    """Generate RSA public/private key pair."""
    key = RSA.generate(bits)
    private_key = key.export_key()
    public_key = key.publickey().export_key()
    return private_key, public_key

def save_keys(private_key, public_key):
    """Save keys to files."""
    with open("private_key.pem", "wb") as f:
        f.write(private_key)
    with open("public_key.pem", "wb") as f:
        f.write(public_key)
    print("Keys saved to private_key.pem and public_key.pem")

def load_keys():
    """Load keys from files."""
    with open("private_key.pem", "rb") as f:
        private_key = RSA.import_key(f.read())
    with open("public_key.pem", "rb") as f:
        public_key = RSA.import_key(f.read())
    return private_key, public_key


# ─────────────────────────────────────────
# 2. ENCRYPTION & DECRYPTION
# ─────────────────────────────────────────

def encrypt(message: str, public_key) -> str:
    """Encrypt message using recipient's public key."""
    if isinstance(public_key, bytes):
        public_key = RSA.import_key(public_key)
    
    cipher = PKCS1_OAEP.new(public_key)
    ciphertext = cipher.encrypt(message.encode('utf-8'))
    return base64.b64encode(ciphertext).decode('utf-8')

def decrypt(ciphertext_b64: str, private_key) -> str:
    """Decrypt message using private key."""
    if isinstance(private_key, bytes):
        private_key = RSA.import_key(private_key)
    
    ciphertext = base64.b64decode(ciphertext_b64)
    cipher = PKCS1_OAEP.new(private_key)
    plaintext = cipher.decrypt(ciphertext)
    return plaintext.decode('utf-8')


# ─────────────────────────────────────────
# 3. DIGITAL SIGNATURE
# ─────────────────────────────────────────

def sign(message: str, private_key) -> str:
    """Sign a message using private key."""
    if isinstance(private_key, bytes):
        private_key = RSA.import_key(private_key)
    
    hash_obj = SHA256.new(message.encode('utf-8'))
    signature = pkcs1_15.new(private_key).sign(hash_obj)
    return base64.b64encode(signature).decode('utf-8')

def verify(message: str, signature_b64: str, public_key) -> bool:
    """Verify signature using public key."""
    if isinstance(public_key, bytes):
        public_key = RSA.import_key(public_key)
    
    try:
        hash_obj = SHA256.new(message.encode('utf-8'))
        signature = base64.b64decode(signature_b64)
        pkcs1_15.new(public_key).verify(hash_obj, signature)
        return True
    except (ValueError, TypeError):
        return False


# ─────────────────────────────────────────
# 4. HYBRID ENCRYPTION (RSA + AES)
# ─────────────────────────────────────────

from Crypto.Cipher import AES
from Crypto.Random import get_random_bytes
from Crypto.Util.Padding import pad, unpad

def hybrid_encrypt(message: str, public_key) -> dict:
    """Encrypt large data using AES, encrypt AES key with RSA."""
    if isinstance(public_key, bytes):
        public_key = RSA.import_key(public_key)

    # Generate random AES key
    aes_key = get_random_bytes(32)
    iv = get_random_bytes(16)

    # Encrypt message with AES
    aes_cipher = AES.new(aes_key, AES.MODE_CBC, iv)
    ciphertext = aes_cipher.encrypt(pad(message.encode(), AES.block_size))

    # Encrypt AES key with RSA
    rsa_cipher = PKCS1_OAEP.new(public_key)
    encrypted_aes_key = rsa_cipher.encrypt(aes_key)

    return {
        "encrypted_key": base64.b64encode(encrypted_aes_key).decode(),
        "iv": base64.b64encode(iv).decode(),
        "ciphertext": base64.b64encode(ciphertext).decode()
    }

def hybrid_decrypt(encrypted_data: dict, private_key) -> str:
    """Decrypt hybrid encrypted data."""
    if isinstance(private_key, bytes):
        private_key = RSA.import_key(private_key)

    # Decrypt AES key using RSA
    rsa_cipher = PKCS1_OAEP.new(private_key)
    aes_key = rsa_cipher.decrypt(base64.b64decode(encrypted_data["encrypted_key"]))

    # Decrypt message using AES
    iv = base64.b64decode(encrypted_data["iv"])
    ciphertext = base64.b64decode(encrypted_data["ciphertext"])
    aes_cipher = AES.new(aes_key, AES.MODE_CBC, iv)
    plaintext = unpad(aes_cipher.decrypt(ciphertext), AES.block_size)

    return plaintext.decode('utf-8')


# ─────────────────────────────────────────
# DEMO
# ─────────────────────────────────────────

if __name__ == "__main__":
    print("Generating 2048-bit RSA keys...")
    private_key, public_key = generate_keys(2048)

    message = "Hello! This is a secret RSA message."

    # ── Encryption / Decryption ──
    print("\n" + "=" * 50)
    print("RSA ENCRYPTION / DECRYPTION")
    print("=" * 50)
    encrypted = encrypt(message, public_key)
    print(f"Original:   {message}")
    print(f"Encrypted:  {encrypted[:60]}...")
    decrypted = decrypt(encrypted, private_key)
    print(f"Decrypted:  {decrypted}")

    # ── Digital Signature ──
    print("\n" + "=" * 50)
    print("DIGITAL SIGNATURE")
    print("=" * 50)
    signature = sign(message, private_key)
    print(f"Message:    {message}")
    print(f"Signature:  {signature[:60]}...")
    is_valid = verify(message, signature, public_key)
    print(f"Valid?      {is_valid}")

    # Tampered message test
    tampered = verify("Tampered message!", signature, public_key)
    print(f"Tampered?   {tampered}")

    # ── Hybrid Encryption ──
    print("\n" + "=" * 50)
    print("HYBRID ENCRYPTION (RSA + AES)")
    print("=" * 50)
    long_message = "This is a longer message. " * 20
    hybrid_enc = hybrid_encrypt(long_message, public_key)
    print(f"Encrypted key: {hybrid_enc['encrypted_key'][:40]}...")
    hybrid_dec = hybrid_decrypt(hybrid_enc, private_key)
    print(f"Decrypted OK:  {hybrid_dec[:50]}...")