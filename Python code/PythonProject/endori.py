import tkinter as tk
from tkinter import ttk, scrolledtext, messagebox, filedialog
from Crypto.Cipher import AES
from Crypto.Random import get_random_bytes
from Crypto.Util.Padding import pad, unpad
from Crypto.PublicKey import RSA
from Crypto.Cipher import PKCS1_OAEP
from Crypto.Signature import pkcs1_15
from Crypto.Hash import SHA256
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa
import base64
import hashlib
import sign
import os

# ==================== 第一部分：AES加密算法 ====================
class AESHandler:
    def __init__(self):
        self.key = get_random_bytes(32)  # 256-bit key

    def encrypt_cbc(self, plaintext):
        """AES-CBC模式加密"""
        iv = get_random_bytes(16)
        cipher = AES.new(self.key, AES.MODE_CBC, iv)
        padded = pad(plaintext.encode('utf-8'), AES.block_size)
        ciphertext = cipher.encrypt(padded)
        return {
            "ciphertext": base64.b64encode(ciphertext).decode('utf-8'),
            "iv": base64.b64encode(iv).decode('utf-8')
        }

    def decrypt_cbc(self, ciphertext_b64, iv_b64):
        """AES-CBC模式解密"""
        ciphertext = base64.b64decode(ciphertext_b64)
        iv = base64.b64decode(iv_b64)
        cipher = AES.new(self.key, AES.MODE_CBC, iv)
        decrypted = unpad(cipher.decrypt(ciphertext), AES.block_size)
        return decrypted.decode('utf-8')

    def encrypt_gcm(self, plaintext):
        """AES-GCM模式加密"""
        cipher = AES.new(self.key, AES.MODE_GCM)
        ciphertext, tag = cipher.encrypt_and_digest(plaintext.encode('utf-8'))
        return {
            "ciphertext": base64.b64encode(ciphertext).decode('utf-8'),
            "nonce": base64.b64encode(cipher.nonce).decode('utf-8'),
            "tag": base64.b64encode(tag).decode('utf-8')
        }

    def decrypt_gcm(self, ciphertext_b64, nonce_b64, tag_b64):
        """AES-GCM模式解密"""
        ciphertext = base64.b64decode(ciphertext_b64)
        nonce = base64.b64decode(nonce_b64)
        tag = base64.b64decode(tag_b64)
        cipher = AES.new(self.key, AES.MODE_GCM, nonce=nonce)
        plaintext = cipher.decrypt_and_verify(ciphertext, tag)
        return plaintext.decode('utf-8')


# ==================== 第二部分：RSA加密算法 ====================
class RSAHandler:
    def __init__(self):
        self.private_key, self.public_key = self.generate_keys()

    def generate_keys(self, bits=2048):
        """生成RSA密钥对"""
        key = RSA.generate(bits)
        private_key = key.export_key()
        public_key = key.publickey().export_key()
        return private_key, public_key

    def encrypt(self, message):
        """RSA加密"""
        public_key = RSA.import_key(self.public_key)
        cipher = PKCS1_OAEP.new(public_key)
        ciphertext = cipher.encrypt(message.encode('utf-8'))
        return base64.b64encode(ciphertext).decode('utf-8')

    def decrypt(self, ciphertext_b64):
        """RSA解密"""
        private_key = RSA.import_key(self.private_key)
        ciphertext = base64.b64decode(ciphertext_b64)
        cipher = PKCS1_OAEP.new(private_key)
        plaintext = cipher.decrypt(ciphertext)
        return plaintext.decode('utf-8')

    def sign(self, message):
        """RSA数字签名"""
        private_key = RSA.import_key(self.private_key)
        hash_obj = SHA256.new(message.encode('utf-8'))
        signature = pkcs1_15.new(private_key).sign(hash_obj)
        return base64.b64encode(signature).decode('utf-8')

    def verify(self, message, signature_b64):
        """验证RSA签名"""
        try:
            public_key = RSA.import_key(self.public_key)
            hash_obj = SHA256.new(message.encode('utf-8'))
            signature = base64.b64decode(signature_b64)
            pkcs1_15.new(public_key).verify(hash_obj, signature)
            return True
        except (ValueError, TypeError):
            return False

    def hybrid_encrypt(self, message):
        """混合加密（RSA + AES）"""
        public_key = RSA.import_key(self.public_key)

        # 生成随机AES密钥
        aes_key = get_random_bytes(32)
        iv = get_random_bytes(16)

        # AES加密消息
        aes_cipher = AES.new(aes_key, AES.MODE_CBC, iv)
        ciphertext = aes_cipher.encrypt(pad(message.encode(), AES.block_size))

        # RSA加密AES密钥
        rsa_cipher = PKCS1_OAEP.new(public_key)
        encrypted_aes_key = rsa_cipher.encrypt(aes_key)

        return {
            "encrypted_key": base64.b64encode(encrypted_aes_key).decode(),
            "iv": base64.b64encode(iv).decode(),
            "ciphertext": base64.b64encode(ciphertext).decode()
        }

    def hybrid_decrypt(self, encrypted_data):
        """混合解密"""
        private_key = RSA.import_key(self.private_key)

        # RSA解密AES密钥
        rsa_cipher = PKCS1_OAEP.new(private_key)
        aes_key = rsa_cipher.decrypt(base64.b64decode(encrypted_data["encrypted_key"]))

        # AES解密消息
        iv = base64.b64decode(encrypted_data["iv"])
        ciphertext = base64.b64decode(encrypted_data["ciphertext"])
        aes_cipher = AES.new(aes_key, AES.MODE_CBC, iv)
        plaintext = unpad(aes_cipher.decrypt(ciphertext), AES.block_size)

        return plaintext.decode('utf-8')


# ==================== 第三部分：数字签名证书 ====================
class TBS:
    """TBS模块 - 用于证书生成"""

    @staticmethod
    def get_ras_key():
        """生成RSA密钥对（使用cryptography库）"""
        private_key = rsa.generate_private_key(
            public_exponent=65537,
            key_size=2048
        )
        public_key = private_key.public_key()
        return private_key, public_key

    @staticmethod
    def get_der_data(public_key):
        """获取公钥的DER格式数据"""
        der_data = public_key.public_bytes(
            encoding=serialization.Encoding.DER,
            format=serialization.PublicFormat.SubjectPublicKeyInfo
        )
        return der_data

    @staticmethod
    def padding(data):
        """简单的填充函数"""
        return data + b'\x00' * (64 - len(data) % 64) if len(data) % 64 != 0 else data

    @staticmethod
    def split_into_blocks(data):
        """将数据分块"""
        block_size = 64
        return [data[i:i + block_size] for i in range(0, len(data), block_size)]

    @staticmethod
    def get_final_hash(blocks):
        """计算最终哈希值（简化版）"""
        result = []
        for block in blocks:
            hash_val = hashlib.sha256(block).digest()
            # 将哈希值转换为32位整数列表
            words = [int.from_bytes(hash_val[i:i + 4], 'big') for i in range(0, len(hash_val), 4)]
            result.extend(words)
        return result

    @staticmethod
    def pkcs1_v1_5_pad_for_signing(data):
        """PKCS#1 v1.5 填充用于签名"""
        # DER编码的SHA-256 OID + 哈希值
        digest_info = b'\x30\x31\x30\x0d\x06\x09\x60\x86\x48\x01\x65\x03\x04\x02\x01\x05\x00\x04\x20' + data
        padding_len = 256 - len(digest_info) - 3
        padded = b'\x00\x01' + b'\xff' * padding_len + b'\x00' + digest_info
        return padded

    @staticmethod
    def rsa_sign(data, n, d):
        """RSA签名"""
        # 将填充后的数据转换为整数
        m = int.from_bytes(data, 'big')
        # 计算签名
        signature = pow(m, d, n)
        # 转换为字节
        return signature.to_bytes(256, 'big')

    @staticmethod
    def get_cert_der(data, signature):
        """生成证书DER数据"""
        # 简化版：组合数据和签名
        return data + signature


class CertificateHandler:
    """证书处理器"""

    def __init__(self):
        self.private_key, self.public_key = TBS.get_ras_key()
        self.private_number = self.private_key.private_numbers()
        self.n = self.private_number.public_numbers.n
        self.d = self.private_number.d

    def generate_certificate(self):
        """生成数字签名证书"""
        data = TBS.get_der_data(self.public_key)
        padde_data = TBS.padding(data)
        b = TBS.split_into_blocks(padde_data)
        my_hash = TBS.get_final_hash(b)

        std_hash = hashlib.sha256(data).digest()

        my_hash_bytes = b''.join(word.to_bytes(4, 'big') for word in my_hash)

        padded_sign = TBS.pkcs1_v1_5_pad_for_signing(my_hash_bytes)
        ori_sign = TBS.rsa_sign(padded_sign, self.n, self.d)

        cert_der = TBS.get_cert_der(data, ori_sign)

        b64 = base64.b64encode(cert_der).decode('ascii')
        pem = "-----BEGIN CERTIFICATE-----\n"
        pem += "\n".join(b64[i:i + 64] for i in range(0, len(b64), 64))
        pem += "\n-----END CERTIFICATE-----\n"

        return pem, std_hash.hex(), my_hash_bytes.hex()


# ==================== 第四部分：图形界面 ====================
class CryptoApp:
    def __init__(self, root):
        self.root = root
        self.root.title("加密算法图形化工具")
        self.root.geometry("900x700")

        # 初始化各个处理器
        self.aes_handler = AESHandler()
        self.rsa_handler = RSAHandler()
        self.cert_handler = CertificateHandler()

        # 当前选择的算法
        self.current_algorithm = tk.StringVar(value="AES")
        self.current_aes_mode = tk.StringVar(value="CBC")
        self.current_rsa_operation = tk.StringVar(value="加密/解密")

        self.setup_ui()

    def setup_ui(self):
        # 创建主框架
        main_frame = ttk.Frame(self.root, padding="10")
        main_frame.grid(row=0, column=0, sticky=(tk.W, tk.E, tk.N, tk.S))

        # 算法选择框架
        algo_frame = ttk.LabelFrame(main_frame, text="算法选择", padding="10")
        algo_frame.grid(row=0, column=0, columnspan=2, sticky=(tk.W, tk.E), pady=5)

        ttk.Radiobutton(algo_frame, text="AES", variable=self.current_algorithm,
                        value="AES", command=self.on_algorithm_change).grid(row=0, column=0, padx=5)
        ttk.Radiobutton(algo_frame, text="RSA", variable=self.current_algorithm,
                        value="RSA", command=self.on_algorithm_change).grid(row=0, column=1, padx=5)
        ttk.Radiobutton(algo_frame, text="数字签名证书", variable=self.current_algorithm,
                        value="CERT", command=self.on_algorithm_change).grid(row=0, column=2, padx=5)

        # 子模式选择框架
        self.mode_frame = ttk.LabelFrame(main_frame, text="模式选择", padding="10")
        self.mode_frame.grid(row=1, column=0, columnspan=2, sticky=(tk.W, tk.E), pady=5)

        # 输入框架
        input_frame = ttk.LabelFrame(main_frame, text="输入信息", padding="10")
        input_frame.grid(row=2, column=0, columnspan=2, sticky=(tk.W, tk.E), pady=5)

        ttk.Label(input_frame, text="请输入要处理的信息:").grid(row=0, column=0, sticky=tk.W)

        self.input_text = scrolledtext.ScrolledText(input_frame, height=5, width=80)
        self.input_text.grid(row=1, column=0, columnspan=2, pady=5)

        # 按钮框架
        button_frame = ttk.Frame(main_frame)
        button_frame.grid(row=3, column=0, columnspan=2, pady=10)

        self.action_button = ttk.Button(button_frame, text="加密", command=self.on_action)
        self.action_button.grid(row=0, column=0, padx=5)

        ttk.Button(button_frame, text="清空", command=self.clear_all).grid(row=0, column=1, padx=5)
        ttk.Button(button_frame, text="保存证书", command=self.save_certificate).grid(row=0, column=2, padx=5)

        # 输出框架
        output_frame = ttk.LabelFrame(main_frame, text="输出结果", padding="10")
        output_frame.grid(row=4, column=0, columnspan=2, sticky=(tk.W, tk.E, tk.N, tk.S), pady=5)

        self.output_text = scrolledtext.ScrolledText(output_frame, height=15, width=80)
        self.output_text.grid(row=0, column=0, pady=5)

        # 初始化模式选择
        self.on_algorithm_change()

    def on_algorithm_change(self):
        """算法改变时的处理"""
        # 清除模式框架中的现有控件
        for widget in self.mode_frame.winfo_children():
            widget.destroy()

        algorithm = self.current_algorithm.get()

        if algorithm == "AES":
            ttk.Radiobutton(self.mode_frame, text="CBC模式", variable=self.current_aes_mode,
                            value="CBC").grid(row=0, column=0, padx=5)
            ttk.Radiobutton(self.mode_frame, text="GCM模式", variable=self.current_aes_mode,
                            value="GCM").grid(row=0, column=1, padx=5)
            self.action_button.config(text="加密")

        elif algorithm == "RSA":
            ttk.Radiobutton(self.mode_frame, text="加密/解密", variable=self.current_rsa_operation,
                            value="加密/解密").grid(row=0, column=0, padx=5)
            ttk.Radiobutton(self.mode_frame, text="数字签名", variable=self.current_rsa_operation,
                            value="数字签名").grid(row=0, column=1, padx=5)
            ttk.Radiobutton(self.mode_frame, text="混合加密", variable=self.current_rsa_operation,
                            value="混合加密").grid(row=0, column=2, padx=5)
            self.action_button.config(text="执行")

        elif algorithm == "CERT":
            ttk.Label(self.mode_frame, text="生成X.509数字证书").grid(row=0, column=0, padx=5)
            self.action_button.config(text="生成证书")

    def on_action(self):
        """执行操作"""
        algorithm = self.current_algorithm.get()
        self.output_text.delete(1.0, tk.END)

        try:
            if algorithm == "AES":
                self.do_aes_operation()
            elif algorithm == "RSA":
                self.do_rsa_operation()
            elif algorithm == "CERT":
                self.do_cert_operation()
        except Exception as e:
            messagebox.showerror("错误", f"操作失败: {str(e)}")

    def do_aes_operation(self):
        """执行AES操作"""
        plaintext = self.input_text.get(1.0, tk.END).strip()
        if not plaintext:
            messagebox.showwarning("警告", "请输入要加密的信息")
            return

        mode = self.current_aes_mode.get()

        if mode == "CBC":
            # 加密
            encrypted = self.aes_handler.encrypt_cbc(plaintext)
            self.output_text.insert(tk.END, "=== AES-CBC 加密结果 ===\n\n")
            self.output_text.insert(tk.END, f"密文: {encrypted['ciphertext']}\n")
            self.output_text.insert(tk.END, f"IV: {encrypted['iv']}\n\n")

            # 解密验证
            decrypted = self.aes_handler.decrypt_cbc(encrypted['ciphertext'], encrypted['iv'])
            self.output_text.insert(tk.END, f"解密验证: {decrypted}\n")

        else:  # GCM
            encrypted = self.aes_handler.encrypt_gcm(plaintext)
            self.output_text.insert(tk.END, "=== AES-GCM 加密结果 ===\n\n")
            self.output_text.insert(tk.END, f"密文: {encrypted['ciphertext']}\n")
            self.output_text.insert(tk.END, f"Nonce: {encrypted['nonce']}\n")
            self.output_text.insert(tk.END, f"认证标签: {encrypted['tag']}\n\n")

            decrypted = self.aes_handler.decrypt_gcm(encrypted['ciphertext'], encrypted['nonce'], encrypted['tag'])
            self.output_text.insert(tk.END, f"解密验证: {decrypted}\n")

    def do_rsa_operation(self):
        """执行RSA操作"""
        text = self.input_text.get(1.0, tk.END).strip()
        if not text:
            messagebox.showwarning("警告", "请输入信息")
            return

        operation = self.current_rsa_operation.get()

        if operation == "加密/解密":
            encrypted = self.rsa_handler.encrypt(text)
            self.output_text.insert(tk.END, "=== RSA 加密结果 ===\n\n")
            self.output_text.insert(tk.END, f"密文: {encrypted}\n\n")

            decrypted = self.rsa_handler.decrypt(encrypted)
            self.output_text.insert(tk.END, f"解密结果: {decrypted}\n")

        elif operation == "数字签名":
            signature = self.rsa_handler.sign(text)
            self.output_text.insert(tk.END, "=== RSA 数字签名 ===\n\n")
            self.output_text.insert(tk.END, f"签名: {signature}\n\n")

            is_valid = self.rsa_handler.verify(text, signature)
            self.output_text.insert(tk.END, f"签名验证: {'有效' if is_valid else '无效'}\n")

        else:  # 混合加密
            hybrid = self.rsa_handler.hybrid_encrypt(text)
            self.output_text.insert(tk.END, "=== RSA+AES 混合加密 ===\n\n")
            self.output_text.insert(tk.END, f"加密的AES密钥: {hybrid['encrypted_key']}\n")
            self.output_text.insert(tk.END, f"IV: {hybrid['iv']}\n")
            self.output_text.insert(tk.END, f"密文: {hybrid['ciphertext']}\n\n")

            decrypted = self.rsa_handler.hybrid_decrypt(hybrid)
            self.output_text.insert(tk.END, f"解密结果: {decrypted}\n")

    def do_cert_operation(self):
        """执行证书生成操作"""
        pem, std_hash, my_hash = self.cert_handler.generate_certificate()

        self.output_text.insert(tk.END, "=== 数字证书生成结果 ===\n\n")
        self.output_text.insert(tk.END, f"标准库哈希值: {std_hash}\n\n")
        self.output_text.insert(tk.END, f"手动计算哈希值: {my_hash}\n\n")
        self.output_text.insert(tk.END, "PEM格式证书:\n")
        self.output_text.insert(tk.END, pem)

        # 保存证书
        self.last_cert_pem = pem

    def save_certificate(self):
        """保存证书到文件"""
        if hasattr(self, 'last_cert_pem'):
            file_path = filedialog.asksaveasfilename(
                defaultextension=".pem",
                filetypes=[("PEM files", "*.pem"), ("All files", "*.*")]
            )
            if file_path:
                with open(file_path, 'w') as f:
                    f.write(self.last_cert_pem)
                messagebox.showinfo("成功", f"证书已保存到: {file_path}")
        else:
            messagebox.showwarning("警告", "没有可保存的证书，请先生成证书")

    def clear_all(self):
        """清空所有输入输出"""
        self.input_text.delete(1.0, tk.END)
        self.output_text.delete(1.0, tk.END)


# ==================== 主程序入口 ====================
def main():
    root = tk.Tk()
    app = CryptoApp(root)
    root.mainloop()


if __name__ == "__main__":
    main()