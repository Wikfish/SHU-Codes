from Crypto.Cipher import AES
from Crypto.Random import get_random_bytes
from Crypto.Util.Padding import pad, unpad
import base64
# ─────────────────────────────────────────
# AES-CBC Mode (most common secure mode)
# ─────────────────────────────────────────
def encrypt_cbc(plaintext: str, key: bytes) -> dict:
    """Encrypt plaintext using AES-CBC mode."""
    iv = get_random_bytes(16)  # Random 16-byte IV
    cipher = AES.new(key, AES.MODE_CBC, iv)
    
    padded = pad(plaintext.encode('utf-8'), AES.block_size)
    ciphertext = cipher.encrypt(padded)
    
    return {
        "ciphertext": base64.b64encode(ciphertext).decode('utf-8'),
        "iv": base64.b64encode(iv).decode('utf-8')
    }
def decrypt_cbc(ciphertext_b64: str, iv_b64: str, key: bytes) -> str:
    """Decrypt ciphertext using AES-CBC mode."""
    ciphertext = base64.b64decode(ciphertext_b64)
    iv = base64.b64decode(iv_b64)
    
    cipher = AES.new(key, AES.MODE_CBC, iv)
    decrypted = unpad(cipher.decrypt(ciphertext), AES.block_size)
    
    return decrypted.decode('utf-8')
# ─────────────────────────────────────────
# AES-GCM Mode (authenticated encryption)
# ─────────────────────────────────────────
def encrypt_gcm(plaintext: str, key: bytes) -> dict:
    """Encrypt using AES-GCM (provides authentication tag)."""
    cipher = AES.new(key, AES.MODE_GCM)
    ciphertext, tag = cipher.encrypt_and_digest(plaintext.encode('utf-8'))
    
    return {
        "ciphertext": base64.b64encode(ciphertext).decode('utf-8'),
        "nonce": base64.b64encode(cipher.nonce).decode('utf-8'),
        "tag": base64.b64encode(tag).decode('utf-8')
    }
def decrypt_gcm(ciphertext_b64: str, nonce_b64: str, tag_b64: str, key: bytes) -> str:
    """Decrypt using AES-GCM and verify authentication tag."""
    ciphertext = base64.b64decode(ciphertext_b64)
    nonce = base64.b64decode(nonce_b64)
    tag = base64.b64decode(tag_b64)
    
    cipher = AES.new(key, AES.MODE_GCM, nonce=nonce)
    plaintext = cipher.decrypt_and_verify(ciphertext, tag)
    
    return plaintext.decode('utf-8')
# ─────────────────────────────────────────
# Demo
# ─────────────────────────────────────────
if __name__ == "__main__":
    # Generate a random 256-bit (32-byte) key
    key = get_random_bytes(32)
    message = "Hello, this is a secret message!"
    print("=" * 50)
    print("AES-CBC Mode")
    print("=" * 50)
    encrypted = encrypt_cbc(message, key)
    print(f"Original:   {message}")
    print(f"Ciphertext: {encrypted['ciphertext']}")
    print(f"IV:         {encrypted['iv']}")
    
    decrypted = decrypt_cbc(encrypted['ciphertext'], encrypted['iv'], key)
    print(f"Decrypted:  {decrypted}")
    print("\n" + "=" * 50)
    print("AES-GCM Mode")
    print("=" * 50)
    encrypted_gcm = encrypt_gcm(message, key)
    print(f"Original:   {message}")
    print(f"Ciphertext: {encrypted_gcm['ciphertext']}")
    print(f"Nonce:      {encrypted_gcm['nonce']}")
    print(f"Auth Tag:   {encrypted_gcm['tag']}")
    
    decrypted_gcm = decrypt_gcm(
        encrypted_gcm['ciphertext'],
        encrypted_gcm['nonce'],
        encrypted_gcm['tag'],
        key
    )
    print(f"Decrypted:  {decrypted_gcm}")