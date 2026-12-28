#include <jni.h>
extern double asm_calculate(double a, double b, int operation);

JNIEXPORT jdouble JNICALL
Java_com_example_asmcalculator_MainActivity_nativeCalculate(
        JNIEnv *env, jobject thiz, jdouble a, jdouble b, jint operation) {
    (void)env; (void)thiz;
    return asm_calculate(a, b, operation);
}
